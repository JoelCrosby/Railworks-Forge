namespace RailworksForge.Core.Routes;

public interface ITrackService
{
    Task ReplaceTracks(Route route, ReplaceTracksRequest request);

    Task<List<TrackBlueprint>> GetRouteTrackBlueprints(
        Route route,
        IProgress<RouteTrackProgress> progress,
        CancellationToken cancellationToken);

    List<string> GetProviders();

    List<string> GetProducts(string provider);

    Task<ProductTracks> GetTracks(string providerName, string productName, CancellationToken cancellationToken);
}
