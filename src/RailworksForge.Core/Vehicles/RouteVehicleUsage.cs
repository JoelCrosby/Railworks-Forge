using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Vehicles;

public sealed record RouteVehicleUsage
{
    public required Blueprint Blueprint { get; init; }

    public required string Name { get; init; }

    public required BlueprintType BlueprintType { get; init; }

    public required int VehicleCount { get; init; }

    public required IReadOnlyList<Scenario> Scenarios { get; init; }

    public bool IsInstalled { get; init; }
}

public sealed record RouteVehicleReplacement
{
    public required Blueprint Target { get; init; }

    public required RollingStockEntry Replacement { get; init; }

    public required IReadOnlyList<Scenario> Scenarios { get; init; }
}

public sealed record ScenarioVehicleReplacementResult
{
    public required Scenario Scenario { get; init; }

    public int VehiclesReplaced { get; init; }

    public string? Error { get; init; }
}

public sealed record RouteVehicleReplacementProgress
{
    public required int Completed { get; init; }

    public required int Total { get; init; }

    public required ScenarioVehicleReplacementResult Result { get; init; }
}
