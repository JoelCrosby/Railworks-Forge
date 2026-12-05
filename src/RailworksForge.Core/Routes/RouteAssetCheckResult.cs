using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;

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

    // The Steam add-on that ships the blueprint's product, when the game's DLC list names one.
    public ContentOrigin Origin { get; init; } = ContentOrigin.None;
}

public sealed record RouteAssetCheckResult
{
    public required DateTimeOffset CheckedAt { get; init; }

    public required TimeSpan Duration { get; init; }

    public required int FilesRead { get; init; }

    public required int BlueprintCount { get; init; }

    public required List<MissingAsset> Missing { get; init; }
}
