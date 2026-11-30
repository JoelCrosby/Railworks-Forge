using System.Text.Json.Serialization;

namespace RailworksForge.Core.Content;

internal sealed record SteamDatabaseFile
{
    [JsonPropertyName("addOns")]
    public List<SteamDatabaseAddOn> AddOns { get; init; } = [];
}

internal sealed record SteamDatabaseAddOn
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("title")]
    public string? Title { get; init; }

    [JsonPropertyName("bundle")]
    public bool Bundle { get; init; }

    [JsonPropertyName("providedRoutes")]
    public List<SteamDatabaseRoute>? ProvidedRoutes { get; init; }

    [JsonPropertyName("providedScenarios")]
    public List<SteamDatabaseScenario>? ProvidedScenarios { get; init; }

    [JsonPropertyName("providedBPSets")]
    public List<SteamDatabaseBlueprintSet>? ProvidedBlueprintSets { get; init; }
}

internal sealed record SteamDatabaseRoute
{
    [JsonPropertyName("route")]
    public string? Route { get; init; }
}

internal sealed record SteamDatabaseScenario
{
    [JsonPropertyName("route")]
    public string? Route { get; init; }

    [JsonPropertyName("scenario")]
    public string? Scenario { get; init; }
}

internal sealed record SteamDatabaseBlueprintSet
{
    [JsonPropertyName("provider")]
    public string? Provider { get; init; }

    [JsonPropertyName("product")]
    public string? Product { get; init; }
}
