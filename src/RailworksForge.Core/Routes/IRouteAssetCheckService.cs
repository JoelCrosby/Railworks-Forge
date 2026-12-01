namespace RailworksForge.Core.Routes;

public interface IRouteAssetCheckService
{
    Task<RouteAssetCheckResult> CheckAssets(Route route, IProgress<AssetCheckProgress> progress, CancellationToken cancellationToken);
}
