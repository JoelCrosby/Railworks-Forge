using NSubstitute;

using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Vehicles;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.Services;

[Collection(GlobalStateCollection.Name)]
public class RouteActionsServiceTests
{
    private readonly RouteViewModel _route = new(TestData.Route());
    private readonly IRouteService _routes = Substitute.For<IRouteService>();
    private readonly ITrackService _tracks = Substitute.For<ITrackService>();
    private readonly IImageService _images = Substitute.For<IImageService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly IRouteVehicleService _routeVehicles = Substitute.For<IRouteVehicleService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly ILauncherService _launcher = Substitute.For<ILauncherService>();
    private readonly LoadingOperation _loading = new();
    private readonly RouteActionsService _service;

    public RouteActionsServiceTests()
    {
        var dispatcher = Fakes.ImmediateDispatcher();

        _service = new RouteActionsService(
            _routes,
            _tracks,
            _images,
            _routeVehicles,
            dispatcher,
            _dialogs);
    }

    [Fact]
    public async Task ReplaceTrack_ReplacesTheChosenTracks()
    {
        var request = new ReplaceTracksRequest { Replacements = [] };
        var dialog = new ReplaceTrackViewModel(_route.Model, _tracks, _dialogs);
        _dialogs.Create<ReplaceTrackViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns(request);

        await _service.ReplaceTrack(_route, _loading);

        await _tracks.Received(1).ReplaceTracks(_route.Model, request);
    }

    [Fact]
    public async Task ReplaceTrack_CancelledDialog_ReplacesNothing()
    {
        var dialog = new ReplaceTrackViewModel(_route.Model, _tracks, _dialogs);
        _dialogs.Create<ReplaceTrackViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns((ReplaceTracksRequest?)null);

        await _service.ReplaceTrack(_route, _loading);

        await _tracks.DidNotReceiveWithAnyArgs().ReplaceTracks(default!, default!);
    }

    [Fact]
    public async Task ReplaceVehicle_ReplacesInTheChosenScenariosAndReportsProgress()
    {
        var scenario = TestData.Scenario();
        var replacement = GivenVehicleReplacement(scenario);
        var messages = new List<string>();
        _routeVehicles
            .ReplaceVehicle(
                replacement,
                Arg.Any<IProgress<RouteVehicleReplacementProgress>>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var result = new ScenarioVehicleReplacementResult { Scenario = scenario, VehiclesReplaced = 3 };

                call.Arg<IProgress<RouteVehicleReplacementProgress>>().Report(
                    new RouteVehicleReplacementProgress { Completed = 1, Total = 1, Result = result });
                messages.Add(_loading.Message);

                return Task.FromResult(new List<ScenarioVehicleReplacementResult> { result });
            });

        var outcome = await _service.ReplaceVehicle(_route, [scenario], _loading);

        Assert.Equal(new VehicleReplacementOutcome(1, null), outcome);
        Assert.Equal([string.Format(Strings.replacing_vehicle_progress.CurrentValue, 1, 1)], messages);
    }

    [Fact]
    public async Task ReplaceVehicle_DescribesTheScenariosThatCouldNotBeChanged()
    {
        var changed = TestData.Scenario("1A01 Euston - Glasgow");
        var failed = TestData.Scenario("1S96 Willesden - Shieldmuir");
        var replacement = GivenVehicleReplacement(changed, failed);
        _routeVehicles
            .ReplaceVehicle(default!, default!, default)
            .ReturnsForAnyArgs(
            [
                new ScenarioVehicleReplacementResult { Scenario = changed, VehiclesReplaced = 2 },
                new ScenarioVehicleReplacementResult { Scenario = failed, Error = "bad file" },
            ]);

        var outcome = await _service.ReplaceVehicle(_route, replacement.Scenarios, _loading);

        Assert.Equal(1, outcome!.ChangedScenarios);
        Assert.Equal(
            $"{string.Format(Strings.replace_vehicle_failed.CurrentValue, 1, 1)}\n{failed.Name}: bad file",
            outcome.FailureText);
    }

    [Fact]
    public async Task ReplaceVehicle_StoppedPartWay_ReportsTheScenariosAlreadyChanged()
    {
        var changed = TestData.Scenario("1A01 Euston - Glasgow");
        var untouched = TestData.Scenario("1S96 Willesden - Shieldmuir");
        var replacement = GivenVehicleReplacement(changed, untouched);
        var failures = new List<LoadingFailure>();
        _routeVehicles
            .ReplaceVehicle(default!, default!, default)
            .ReturnsForAnyArgs(async call =>
            {
                var result = new ScenarioVehicleReplacementResult { Scenario = changed, VehiclesReplaced = 2 };
                var token = call.Arg<CancellationToken>();

                call.Arg<IProgress<RouteVehicleReplacementProgress>>().Report(
                    new RouteVehicleReplacementProgress { Completed = 1, Total = 2, Result = result });
                _loading.Cancel();
                await Task.Delay(Timeout.Infinite, token);

                return new List<ScenarioVehicleReplacementResult>();
            });
        LoadingOperation.UnobservedFailure += failures.Add;

        try
        {
            var outcome = await _service.ReplaceVehicle(_route, replacement.Scenarios, _loading);

            Assert.Null(outcome);
        }
        finally
        {
            LoadingOperation.UnobservedFailure -= failures.Add;
        }

        var stoppedText = string.Format(Strings.replace_vehicle_stopped.CurrentValue, 1, 2, 1);
        var failure = Assert.Single(failures);

        Assert.Equal(stoppedText, failure.Message);
    }

    [Fact]
    public async Task ReplaceVehicle_CancelledDialog_ReplacesNothing()
    {
        var dialog = CreateReplaceVehicleDialog([]);
        _dialogs.Create<ReplaceScenarioVehicleViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns((RouteVehicleReplacement?)null);

        var outcome = await _service.ReplaceVehicle(_route, [], _loading);

        Assert.Null(outcome);
        await _routeVehicles.DidNotReceiveWithAnyArgs().ReplaceVehicle(default!, default!, default);
    }

    private RouteVehicleReplacement GivenVehicleReplacement(params Scenario[] scenarios)
    {
        var replacement = new RouteVehicleReplacement
        {
            Target = TestData.Blueprint(),
            Replacement = new RollingStockEntry
            {
                Blueprint = TestData.Blueprint(@"RailVehicles\Class86.xml"),
                LocomotiveName = "Class 86",
                DisplayName = string.Empty,
                BlueprintType = Core.Assets.BlueprintType.Engine,
            },
            Scenarios = scenarios,
        };
        var dialog = CreateReplaceVehicleDialog(scenarios);

        _dialogs.Create<ReplaceScenarioVehicleViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns(replacement);

        return replacement;
    }

    private ReplaceScenarioVehicleViewModel CreateReplaceVehicleDialog(IReadOnlyList<Scenario> scenarios)
    {
        var indexes = Substitute.For<IVehicleIndexService>();

        return new ReplaceScenarioVehicleViewModel(
            _route.Model,
            scenarios,
            _routeVehicles,
            indexes,
            _dialogs);
    }

    [Fact]
    public async Task RestoreBackup_RestoresTheChosenBackupAndRenamesTheRoute()
    {
        var backup = Backup();
        var restored = _route.Model with { Name = "West Coast Main Line" };
        var dialog = CreateRestoreBackupDialog(backup);
        _routes.GetBackups(_route.Model).Returns([backup]);
        _dialogs.Create<RestoreBackupViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns(backup);
        _routes.RestoreBackup(_route.Model, backup, Arg.Any<CancellationToken>()).Returns(restored);

        var wasRestored = await _service.RestoreBackup(_route, _loading);

        Assert.True(wasRestored);
        Assert.Equal("West Coast Main Line", _route.Name);
        _images.Received(1).InvalidateRouteImage(restored);
    }

    [Fact]
    public async Task RestoreBackup_CancelledDialog_RestoresNothing()
    {
        var dialog = CreateRestoreBackupDialog(Backup());
        _dialogs.Create<RestoreBackupViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns((BackupArchive?)null);

        var wasRestored = await _service.RestoreBackup(_route, _loading);

        Assert.False(wasRestored);
        await _routes.DidNotReceiveWithAnyArgs().RestoreBackup(default!, default!, default);
    }

    private static BackupArchive Backup()
    {
        return new BackupArchive
        {
            Path = "backup-2026-12-05_09-12-44-1a2b3c.zip",
            CreatedAt = new DateTimeOffset(2026, 12, 5, 9, 12, 44, TimeSpan.Zero),
            Reason = BackupReason.RouteDetails,
            Files = ["RouteProperties.xml"],
            Size = 2048,
        };
    }

    private RestoreBackupViewModel CreateRestoreBackupDialog(BackupArchive backup)
    {
        var target = new BackupTarget
        {
            Name = _route.Name,
            BackupDirectory = "/config/backups/routes/route",
            Backups = [backup],
        };

        return new RestoreBackupViewModel(target, _launcher);
    }

    [Fact]
    public async Task EditDetails_SavesTheEditedDetailsAndRenamesTheRoute()
    {
        var details = new RouteDetails { Name = LocalisedText.From((GameLanguage.English, "West Coast Main Line")) };
        var edited = details with { Name = LocalisedText.From((GameLanguage.English, "WCML South")) };
        var renamed = _route.Model with { Name = "WCML South" };
        _routes.GetDetails(_route.Model).Returns(details);
        _dialogs.Show(Arg.Any<EditRouteDetailsViewModel>()).Returns(edited);
        _routes.UpdateDetails(_route.Model, edited).Returns(renamed);

        var saved = await _service.EditDetails(_route, _loading);

        Assert.True(saved);
        await _routes.Received(1).UpdateDetails(Arg.Any<Route>(), edited);
        Assert.Equal("WCML South", _route.Name);
        Assert.Equal("wcml south", _route.SearchIndex);
    }

    [Fact]
    public async Task EditDetails_CancelledDialog_SavesNothing()
    {
        var details = new RouteDetails { Name = LocalisedText.From((GameLanguage.English, "West Coast Main Line")) };
        _routes.GetDetails(_route.Model).Returns(details);
        _dialogs.Show(Arg.Any<EditRouteDetailsViewModel>()).Returns((RouteDetails?)null);

        var saved = await _service.EditDetails(_route, _loading);

        Assert.False(saved);
        await _routes.DidNotReceiveWithAnyArgs().UpdateDetails(default!, default!);
    }

    [Fact]
    public async Task EditDetails_ShowsAFailedLoadWithoutOpeningTheDialog()
    {
        _routes.GetDetails(_route.Model).Returns(Task.FromException<RouteDetails>(new IOException("archive is locked")));

        await _service.EditDetails(_route, _loading);

        Assert.Equal("archive is locked", _loading.ErrorMessage);
        await _dialogs.DidNotReceiveWithAnyArgs().Show(Arg.Any<EditRouteDetailsViewModel>());
    }

    [Fact]
    public async Task ChangeImage_SavesTheNewImageAndRereadsTheThumbnail()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47];
        var change = new RouteImageChange { Image = png };
        ShowImageDialogReturning(change);

        await _service.ChangeImage(_route, _loading);

        await _routes.Received(1).UpdateImage(_route.Model, png, Arg.Any<CancellationToken>());
        _images.Received(1).InvalidateRouteImage(_route.Model);
        _images.Received(1).GetRouteImage(_route.Model);
    }

    [Fact]
    public async Task ChangeImage_RestoresTheOriginalImage()
    {
        ShowImageDialogReturning(RouteImageChange.RestoreOriginal);

        await _service.ChangeImage(_route, _loading);

        await _routes.Received(1).RestoreOriginalImage(_route.Model, Arg.Any<CancellationToken>());
        await _routes.DidNotReceiveWithAnyArgs().UpdateImage(default!, default!, default);
    }

    [Fact]
    public async Task ChangeImage_CancelledDialog_ChangesNothing()
    {
        ShowImageDialogReturning(null);

        await _service.ChangeImage(_route, _loading);

        await _routes.DidNotReceiveWithAnyArgs().UpdateImage(default!, default!, default);
        await _routes.DidNotReceiveWithAnyArgs().RestoreOriginalImage(default!, default);
    }

    private void ShowImageDialogReturning(RouteImageChange? change)
    {
        var dialog = new ChangeRouteImageViewModel(
            _route,
            _routes,
            Substitute.For<IRouteImageEncoder>(),
            Substitute.For<IStoragePickerService>(),
            _clipboard);
        _dialogs.Create<ChangeRouteImageViewModel>(_route).Returns(dialog);
        _dialogs.Show(dialog).Returns(change);
    }

    [Fact]
    public async Task CheckAssets_OpensTheAssetCheckForThisRoute()
    {
        var dialog = new CheckAssetsViewModel(
            _route.Model,
            Substitute.For<IRouteAssetCheckService>(),
            _clipboard,
            _launcher,
            _dialogs);
        _dialogs.Create<CheckAssetsViewModel>(_route.Model).Returns(dialog);

        await _service.CheckAssets(_route);

        await _dialogs.Received(1).Show(dialog);
    }
}
