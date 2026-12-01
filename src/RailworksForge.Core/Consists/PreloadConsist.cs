using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Vehicles;

using Serilog;

namespace RailworksForge.Core.Consists;

public class PreloadConsist
{
    public required string LocomotiveName { get; init; }

    public required string DisplayName { get; init; }

    public LocoClass EngineType { get; init; }

    public string? EraStartYear { get; init; }

    public string? EraEndYear { get; init; }

    public required List<ConsistEntry> ConsistEntries { get; init; }

    public required Blueprint Blueprint { get; init; }

    public required bool IsReskin { get; init; }

    public static async Task<PreloadConsist?> Parse(IElement el)
    {
        var locomotiveName = el.SelectLocalisedStringContent("LocoName");
        var displayName = el.SelectLocalisedStringContent("DisplayName");
        var engineType = el.SelectTextContent("EngineType");
        var eraStartYear = el.SelectTextContent("EraStartYear");
        var eraEndYear = el.SelectTextContent("EraEndYear");
        var isReskin = el.FirstElementChild?.NodeName == "cReskinBlueprint";

        var entries = el
            .QuerySelectorAll("cConsistEntry")
            .Select(entry =>  new ConsistEntry
            {
                Flipped = entry.SelectTextContent("Flipped") is "eTrue",
                Blueprint = new Blueprint
                {
                    BlueprintSetIdProvider = entry.SelectTextContent("Provider"),
                    BlueprintSetIdProduct = entry.SelectTextContent("Product"),
                    BlueprintId = entry.SelectTextContent("BlueprintID"),
                },
            })
            .ToList();

        var locomotive = entries.FirstOrDefault();

        if (locomotive is null)
        {
            return null;
        }

        var blueprint = new Blueprint
        {
            BlueprintId = locomotive.Blueprint.BlueprintId,
            BlueprintSetIdProduct = locomotive.Blueprint.BlueprintSetIdProduct,
            BlueprintSetIdProvider = locomotive.Blueprint.BlueprintSetIdProvider,
        };

        // The names come from the loco's own blueprint, which may not be installed; the consist is still listed.
        if (string.IsNullOrEmpty(locomotiveName) && await TryReadLocoDocument(blueprint) is { } locoDocument)
        {
            locomotiveName = locoDocument.SelectLocalisedStringContent("LocoName");
            displayName = locoDocument.SelectLocalisedStringContent("DisplayName");
            engineType = locoDocument.SelectTextContent("EngineType");
            eraStartYear = locoDocument.SelectTextContent("EraStartYear");
            eraEndYear = locoDocument.SelectTextContent("EraEndYear");
        }

        // Without the loco's blueprint there may be no name at all, so the blueprint's file name stands in.
        if (string.IsNullOrEmpty(locomotiveName) && string.IsNullOrEmpty(displayName))
        {
            displayName = Path.GetFileNameWithoutExtension(blueprint.BlueprintId.Replace('\\', '/'));
        }

        return new PreloadConsist
        {
            IsReskin = isReskin,
            Blueprint = blueprint,
            LocomotiveName = locomotiveName,
            DisplayName = displayName,
            EngineType = LocoClassUtils.Parse(engineType),
            EraStartYear = eraStartYear,
            EraEndYear = eraEndYear,
            ConsistEntries = entries,
        };
    }

    private static async Task<IDocument?> TryReadLocoDocument(Blueprint blueprint)
    {
        try
        {
            return await blueprint.GetXmlDocument();
        }
        catch (Exception exception)
        {
            Log.Warning(exception, "Could not read loco blueprint {Blueprint} for a preload consist", blueprint.BlueprintId);

            return null;
        }
    }
}
