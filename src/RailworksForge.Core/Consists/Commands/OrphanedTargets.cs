using AngleSharp.Dom;

namespace RailworksForge.Core.Consists.Commands;

// The vehicle numbers that driver instructions target and that an edit would remove from the scenario.
internal static class OrphanedTargets
{
    public static List<string> ForDeletedConsists(IDocument document, IEnumerable<Consist> consists)
    {
        var consistElements = consists
            .Select(consist => ConsistVehicleElements.FindServiceConsist(document, consist))
            .ToList();
        var vehicles = consistElements.SelectMany(ConsistVehicleElements.GetVehicles).ToList();

        return ServiceVehicleUpdates.FindTargetsOrphanedByRemoving(document, vehicles, consistElements);
    }

    public static List<string> ForDeletedVehicles(
        IDocument document,
        Consist consist,
        IEnumerable<ConsistRailVehicle> vehicles)
    {
        var serviceConsist = ConsistVehicleElements.FindServiceConsist(document, consist);
        var removed = vehicles
            .Select(vehicle => ConsistVehicleElements.FindVehicle(serviceConsist, vehicle))
            .ToList();

        return ServiceVehicleUpdates.FindTargetsOrphanedByRemoving(document, removed, []);
    }

    // A replacement takes over the numbers of the vehicles it replaces by position, so only the vehicles past the
    // replacement's length lose their numbers.
    public static List<string> ForReplacedConsists(
        IDocument document,
        IEnumerable<Consist> consists,
        int replacementLength)
    {
        var removed = consists
            .Select(consist => ConsistVehicleElements.FindServiceConsist(document, consist))
            .SelectMany(element => ConsistVehicleElements.GetVehicles(element).Skip(replacementLength))
            .ToList();

        return ServiceVehicleUpdates.FindTargetsOrphanedByRemoving(document, removed, []);
    }
}
