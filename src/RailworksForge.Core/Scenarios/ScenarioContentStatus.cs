using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;

namespace RailworksForge.Core.Scenarios;

public enum ScenarioContentCheck
{
    Required,

    Full,
}

public sealed record MissingContentProduct(ProductId Product, ContentOrigin Origin);

public sealed record ScenarioContentStatus
{
    public required string ScenarioId { get; init; }

    public required ScenarioContentCheck Check { get; init; }

    public IReadOnlyList<MissingContentProduct> MissingProducts { get; init; } = [];

    public IReadOnlyList<Blueprint> MissingBlueprints { get; init; } = [];

    public string? Error { get; init; }

    public bool HasMissingContent => MissingProducts.Count > 0 || MissingBlueprints.Count > 0;
}

public sealed record ScenarioContentProgress
{
    public required int Completed { get; init; }

    public required int Total { get; init; }

    public required ScenarioContentStatus Status { get; init; }
}
