using RailworksForge.Core.Assets;

namespace RailworksForge.Core.Routes;

public enum MissingAssetReason
{
    ProductNotInstalled,
    FileMissing,
}

public sealed record MissingAsset
{
    public required Blueprint Blueprint { get; init; }

    public required MissingAssetReason Reason { get; init; }

    public required int RouteFileCount { get; init; }
}

public sealed record RouteAssetCheckResult
{
    public required DateTimeOffset CheckedAt { get; init; }

    public required TimeSpan Duration { get; init; }

    public required int FilesRead { get; init; }

    public required int BlueprintCount { get; init; }

    public required List<MissingAsset> Missing { get; init; }
}
