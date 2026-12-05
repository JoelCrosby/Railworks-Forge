using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;

namespace RailworksForge.Core.Consists;

// A preset holds the train's RailVehicles element as it stood in the scenario. Only each vehicle's blueprint,
// reskin and direction are carried over: numbers, loads and positions belong to the scenario it is applied to.
internal static class SavedConsistReader
{
    private const string DeltaNamespace = "http://www.kuju.com/TnT/2003/Delta";

    public static async Task<PreloadConsist> Read(SavedConsist preset, CancellationToken cancellationToken)
    {
        // The element was saved without the root's namespace declaration for its d: attributes.
        var source = $"<Preset xmlns:d=\"{DeltaNamespace}\">{preset.ConsistElement}</Preset>";
        var document = await XmlParser.ParseDocumentAsync(source, cancellationToken);
        var vehicles = document.QuerySelectorAll("RailVehicles > cOwnedEntity");
        var entries = new List<ConsistEntry>();
        var isFirstEngine = false;
        var isLastEngine = false;

        foreach (var vehicle in vehicles)
        {
            if (ReadBlueprint(vehicle.ChildElement("BlueprintID")) is not {} blueprint)
            {
                continue;
            }

            var isEngine = vehicle.QuerySelector("Component cEngine") is not null;

            isFirstEngine = entries.Count is 0 ? isEngine : isFirstEngine;
            isLastEngine = isEngine;
            entries.Add(new ConsistEntry
            {
                Blueprint = blueprint,
                Reskin = ReadBlueprint(vehicle.ChildElement("ReskinBlueprintID")),
                Flipped = vehicle.SelectTextContent("Component Flipped") is "1",
            });
        }

        if (entries.Count is 0)
        {
            throw new InvalidDataException($"the preset {preset.Name} has no vehicles");
        }

        // The scenario lists a service under its locomotive, which is the engine at either end of the train, as it is
        // for a consist read from a scenario.
        var leadsFromBack = !isFirstEngine && isLastEngine;
        var leadBlueprint = leadsFromBack ? entries[^1].Blueprint : entries[0].Blueprint;

        return new PreloadConsist
        {
            LocomotiveName = preset.LocomotiveName,
            DisplayName = preset.Name,
            ConsistEntries = entries,
            Blueprint = leadBlueprint,
            IsReskin = false,
        };
    }

    private static Blueprint? ReadBlueprint(IElement? blueprintElement)
    {
        var absoluteId = blueprintElement?.FirstElementChild;

        if (absoluteId is null)
        {
            return null;
        }

        var blueprintId = absoluteId.ChildElement("BlueprintID").SelectTextContent();

        if (string.IsNullOrEmpty(blueprintId))
        {
            return null;
        }

        return new Blueprint
        {
            BlueprintId = blueprintId,
            BlueprintSetIdProvider = absoluteId.SelectTextContent("Provider"),
            BlueprintSetIdProduct = absoluteId.SelectTextContent("Product"),
        };
    }
}
