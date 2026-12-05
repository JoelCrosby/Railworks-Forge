using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Vehicles;

public interface IRouteVehicleService
{
    Task<List<RouteVehicleUsage>> GetVehicleUsage(IReadOnlyList<Scenario> scenarios, CancellationToken cancellationToken);

    Task<List<ScenarioVehicleReplacementResult>> ReplaceVehicle(RouteVehicleReplacement replacement, IProgress<RouteVehicleReplacementProgress> progress, CancellationToken cancellationToken);
}
