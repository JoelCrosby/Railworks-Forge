namespace RailworksForge.Core.Routes;

public enum RouteTrackStage
{
    ReadingNetwork,
    ReadingNames,
}

// How far loading a route's tracks has got. Reading the network has no count, so its total is 0.
public record RouteTrackProgress
{
    public required RouteTrackStage Stage { get; init; }

    public required int Completed { get; init; }

    public required int Total { get; init; }
}
