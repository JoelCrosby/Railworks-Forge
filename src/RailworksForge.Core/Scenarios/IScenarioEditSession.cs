using RailworksForge.Core.Consists;
using RailworksForge.Core.Vehicles;

namespace RailworksForge.Core.Scenarios;

// Writing the session back to disk is left off the interface; edits are only applied through the editor.
public interface IScenarioEditSession
{
    Scenario Scenario { get; }

    bool HasChanges { get; }

    IReadOnlyList<ScenarioChange> Changes { get; }

    List<Consist> GetConsists(CancellationToken cancellationToken);

    List<ConsistRailVehicle> GetVehicles(Consist consist, CancellationToken cancellationToken);

    Task<string> GetConsistRailVehiclesXml(Consist consist);

    Task AddVehicle(Consist consist, RollingStockEntry vehicle, int? position = null);

    Task ReplaceVehicles(Consist consist, IEnumerable<ConsistRailVehicle> targets, RollingStockEntry replacement);

    Task DeleteVehicles(Consist consist, IEnumerable<ConsistRailVehicle> vehicles);

    Task MoveVehicles(Consist consist, IEnumerable<ConsistRailVehicle> vehicles, int offset);

    Task FlipVehicles(Consist consist, IEnumerable<ConsistRailVehicle> vehicles);

    Task ReplaceConsists(IEnumerable<Consist> targets, PreloadConsist replacement);

    Task DeleteConsists(IEnumerable<Consist> targets);

    // The vehicle numbers that other drivers' instructions target and that an edit would remove from the scenario,
    // leaving those instructions pointing at vehicles that no longer exist.
    Task<IReadOnlyList<string>> GetTargetsOrphanedByDeleting(IEnumerable<Consist> consists);

    Task<IReadOnlyList<string>> GetTargetsOrphanedByDeleting(Consist consist, IEnumerable<ConsistRailVehicle> vehicles);

    Task<IReadOnlyList<string>> GetTargetsOrphanedByReplacing(IEnumerable<Consist> consists, int replacementLength);

    ScenarioDetails GetDetails();

    Task UpdateDetails(ScenarioDetails details);
}
