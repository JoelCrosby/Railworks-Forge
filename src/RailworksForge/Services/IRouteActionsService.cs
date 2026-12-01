using System.Threading.Tasks;

using RailworksForge.ViewModels;

namespace RailworksForge.Services;

public interface IRouteActionsService
{
    Task<bool> EditDetails(RouteViewModel route, LoadingOperation loading);

    Task ChangeImage(RouteViewModel route, LoadingOperation loading);

    Task ReplaceTrack(RouteViewModel route, LoadingOperation loading);

    Task CheckAssets(RouteViewModel route);
}
