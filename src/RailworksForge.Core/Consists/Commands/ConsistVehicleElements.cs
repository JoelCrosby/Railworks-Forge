using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;

namespace RailworksForge.Core.Consists.Commands;

internal static class ConsistVehicleElements
{
    public static IElement FindServiceConsist(IDocument document, Consist consist)
    {
        var serviceConsist = Consist.GetServiceConsist(document, consist);

        if (serviceConsist is null)
        {
            throw new Exception("unable to find scenario consist");
        }

        return serviceConsist;
    }

    public static List<IElement> GetVehicles(IElement serviceConsist)
    {
        return serviceConsist.QuerySelector("RailVehicles") is {} railVehicles
            ? ConsistVehicleOrder.GetVehicles(railVehicles)
            : [];
    }

    public static IElement FindVehicle(IElement serviceConsist, ConsistRailVehicle vehicle)
    {
        var railVehicle = serviceConsist
            .QuerySelectorAll("RailVehicles cOwnedEntity")
            .FirstOrDefault(element => element.GetAttribute("d:id") == vehicle.Id);

        if (railVehicle is null)
        {
            throw new Exception("unable to find rail vehicle in scenario document");
        }

        return railVehicle;
    }

    // The same rule as Consist.GetLeadVehicle: a consist is led by an engine at its front, or else by one at its rear
    // (a propelled train), and otherwise by its first vehicle.
    public static IElement? GetLeadVehicle(IElement railVehicles)
    {
        var vehicles = ConsistVehicleOrder.GetVehicles(railVehicles);

        if (vehicles.Count is 0)
        {
            return null;
        }

        var first = vehicles[0];
        var last = vehicles[^1];

        if (IsEngine(first))
        {
            return first;
        }

        return IsEngine(last) ? last : first;
    }

    private static bool IsEngine(IElement railVehicle)
    {
        var componentName = railVehicle.QuerySelector("Component")?.FirstElementChild?.LocalName;

        return Utilities.ParseBlueprintType(componentName) is BlueprintType.Engine;
    }
}
