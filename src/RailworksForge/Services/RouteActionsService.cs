using System.Threading;
using System.Threading.Tasks;

using Avalonia.Media.Imaging;

using RailworksForge.Core.Routes;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Services;

public class RouteActionsService(
    IRouteService routeService,
    ITrackService trackService,
    IImageService images,
    IDialogService dialogs) : IRouteActionsService
{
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

    public Task CheckAssets(RouteViewModel route)
    {
        var dialog = dialogs.Create<CheckAssetsViewModel>(route.Model);

        return dialogs.Show(dialog);
    }
}
