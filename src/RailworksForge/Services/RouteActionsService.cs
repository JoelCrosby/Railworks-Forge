using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Media.Imaging;
using Avalonia.Threading;

using RailworksForge.Core.Backups;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Vehicles;
using RailworksForge.Translations;
using RailworksForge.Util;
using RailworksForge.ViewModels;

namespace RailworksForge.Services;

public class RouteActionsService(
    IRouteService routeService,
    ITrackService trackService,
    IImageService images,
    IRouteVehicleService routeVehicles,
    IDispatcher dispatcher,
    IDialogService dialogs) : IRouteActionsService
{
    private const int ListedFailureLimit = 8;

    public async Task<bool> EditDetails(RouteViewModel route, LoadingOperation loading)
    {
        var details = await loading.LoadAsync(Strings.loading_details.CurrentValue, _ => routeService.GetDetails(route.Model));

        if (details is null)
        {
            return false;
        }

        var dialog = new EditRouteDetailsViewModel(route.Id, details, route.Origin);
        var edited = await dialogs.Show(dialog);

        if (edited is null)
        {
            return false;
        }

        var saved = false;

        await loading.RunAsync(
            Strings.saving_route_details.CurrentValue,
            _ => routeService.UpdateDetails(route.Model, edited),
            updated =>
            {
                route.Update(updated);
                saved = true;
            },
            allowRetry: false);

        return saved;
    }

    public async Task ChangeImage(RouteViewModel route, LoadingOperation loading)
    {
        var dialog = dialogs.Create<ChangeRouteImageViewModel>(route);
        var change = await dialogs.Show(dialog);

        if (change is null)
        {
            return;
        }

        await loading.RunAsync(
            Strings.saving_route_image.CurrentValue,
            token => SaveImage(route, change, token),
            image => route.ImageBitmap = image,
            allowRetry: false);
    }

    private async Task<Bitmap?> SaveImage(RouteViewModel route, RouteImageChange change, CancellationToken cancellationToken)
    {
        var save = change.Image is { } image
            ? routeService.UpdateImage(route.Model, image, cancellationToken)
            : routeService.RestoreOriginalImage(route.Model, cancellationToken);

        await save;

        images.InvalidateRouteImage(route.Model);

        return images.GetRouteImage(route.Model);
    }

    public async Task ReplaceTrack(RouteViewModel route, LoadingOperation loading)
    {
        var dialog = dialogs.Create<ReplaceTrackViewModel>(route.Model);
        var request = await dialogs.Show(dialog);

        if (request is null)
        {
            return;
        }

        await loading.RunAsync(Strings.replacing_tracks.CurrentValue, _ => trackService.ReplaceTracks(route.Model, request));
    }

    public async Task<VehicleReplacementOutcome?> ReplaceVehicle(
        RouteViewModel route,
        IReadOnlyList<Scenario> scenarios,
        LoadingOperation loading)
    {
        var dialog = dialogs.Create<ReplaceScenarioVehicleViewModel>(route.Model, scenarios);
        var replacement = await dialogs.Show(dialog);

        if (replacement is null)
        {
            return null;
        }

        var total = replacement.Scenarios.Count;
        var finished = new ConcurrentQueue<ScenarioVehicleReplacementResult>();
        var showProgress = new DispatchedProgress<RouteVehicleReplacementProgress>(dispatcher, value =>
        {
            loading.Message = string.Format(
                Strings.replacing_vehicle_progress.CurrentValue,
                value.Completed,
                value.Total);
        });
        var progress = new Progress(value =>
        {
            finished.Enqueue(value.Result);
            showProgress.Report(value);
        });
        var message = string.Format(Strings.replacing_vehicle_progress.CurrentValue, 0, total);
        var completed = default(List<ScenarioVehicleReplacementResult>);

        await loading.RunAsync(
            message,
            token => routeVehicles.ReplaceVehicle(replacement, progress, token),
            results => completed = results,
            allowRetry: false);

        if (completed is null)
        {
            var finishedResults = finished.ToList();
            var changedBeforeStop = finishedResults.Count(result => result.VehiclesReplaced > 0);

            ReportStopped(finishedResults.Count, total, changedBeforeStop);

            return null;
        }

        var changed = completed.Count(result => result.VehiclesReplaced > 0);
        var failures = completed.FindAll(result => result.Error is not null);

        return new VehicleReplacementOutcome(changed, DescribeFailures(changed, failures));
    }

    // The page that started the replacement may have been left, which stops it, so the scenarios already changed are
    // reported where they are seen from any page.
    private static void ReportStopped(int finished, int total, int changed)
    {
        if (changed == 0)
        {
            return;
        }

        var text = string.Format(Strings.replace_vehicle_stopped.CurrentValue, finished, total, changed);

        LoadingOperation.ReportUnobservedFailure(new LoadingFailure(text));
    }

    private static string? DescribeFailures(int changed, List<ScenarioVehicleReplacementResult> failures)
    {
        if (failures.Count == 0)
        {
            return null;
        }

        var heading = string.Format(Strings.replace_vehicle_failed.CurrentValue, changed, failures.Count);
        var lines = failures
            .Take(ListedFailureLimit)
            .Select(failure => $"{failure.Scenario.Name}: {failure.Error}")
            .ToList();
        var unlistedCount = failures.Count - lines.Count;

        if (unlistedCount > 0)
        {
            lines.Add(string.Format(Strings.and_more.CurrentValue, unlistedCount));
        }

        return $"{heading}\n{string.Join('\n', lines)}";
    }

    public Task CheckAssets(RouteViewModel route)
    {
        var dialog = dialogs.Create<CheckAssetsViewModel>(route.Model);

        return dialogs.Show(dialog);
    }

    public async Task<bool> RestoreBackup(RouteViewModel route, LoadingOperation loading)
    {
        var target = new BackupTarget
        {
            Name = route.Name,
            BackupDirectory = route.Model.BackupDirectory,
            Backups = routeService.GetBackups(route.Model),
        };

        var dialog = dialogs.Create<RestoreBackupViewModel>(target);
        var backup = await dialogs.Show(dialog);

        if (backup is null)
        {
            return false;
        }

        var restored = false;

        await loading.RunAsync(
            Strings.restoring_backup.CurrentValue,
            token => RestoreRoute(route, backup, token),
            result =>
            {
                route.Update(result.Route);
                route.ImageBitmap = result.Image;
                restored = true;
            },
            allowRetry: false);

        return restored;
    }

    private sealed record RestoredRoute(Route Route, Bitmap? Image);

    private async Task<RestoredRoute> RestoreRoute(
        RouteViewModel route,
        BackupArchive backup,
        CancellationToken cancellationToken)
    {
        var updated = await routeService.RestoreBackup(route.Model, backup, cancellationToken);

        images.InvalidateRouteImage(updated);

        var image = images.GetRouteImage(updated);

        return new RestoredRoute(updated, image);
    }

    private sealed class Progress(
        Action<RouteVehicleReplacementProgress> report) : IProgress<RouteVehicleReplacementProgress>
    {
        public void Report(RouteVehicleReplacementProgress value)
        {
            report(value);
        }
    }
}
