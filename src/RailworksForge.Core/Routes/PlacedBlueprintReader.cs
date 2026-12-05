using RailworksForge.Core.Assets;
using RailworksForge.Core.Serialization;
using RailworksForge.Xml;

namespace RailworksForge.Core.Routes;

internal sealed record PlacingElements(Func<string, bool> IsPlacing, string XmlSelector);

// Reads straight from the SERZ binary rather than converting to XML, since tiles are mostly numbers that would all be
// formatted as text only to be thrown away, which is around thirty times slower.
internal static class PlacedBlueprintReader
{
    private const string BlueprintIdName = "iBlueprintLibrary::cAbsoluteBlueprintID";

    // Scenery tiles reference blueprints from dynamic entities; track, road and loft networks from section properties.
    public static readonly PlacingElements Route = new(
        static name => name is "cDynamicEntity" or "Network::cSectionGenericProperties",
        "cDynamicEntity iBlueprintLibrary-cAbsoluteBlueprintID, Network-cSectionGenericProperties iBlueprintLibrary-cAbsoluteBlueprintID");

    // A scenario's rail vehicles, and their reskins, are in its consists; objects it places are dynamic entities.
    public static readonly PlacingElements Scenario = new(
        static name => name is "cConsist" or "cDynamicEntity",
        "cConsist iBlueprintLibrary-cAbsoluteBlueprintID, cDynamicEntity iBlueprintLibrary-cAbsoluteBlueprintID");

    public static HashSet<Blueprint> Read(byte[] data)
    {
        return Read(data, Route);
    }

    public static HashSet<Blueprint> Read(byte[] data, PlacingElements placing)
    {
        var isSerz = data.AsSpan().StartsWith("SERZ"u8);

        return isSerz ? ReadSerz(data, placing) : ReadXml(data, placing);
    }

    // Some routes ship tiles saved as XML text under a .bin name, which the game loads all the same.
    private static HashSet<Blueprint> ReadXml(byte[] data, PlacingElements placing)
    {
        using var stream = new MemoryStream(data, writable: false);
        var document = XmlDocuments.Parse(stream);
        var blueprints = new HashSet<Blueprint>();

        foreach (var element in document.QuerySelectorAll(placing.XmlSelector))
        {
            var blueprintId = element.SelectTextContent("BlueprintID");

            if (string.IsNullOrWhiteSpace(blueprintId))
            {
                continue;
            }

            blueprints.Add(new Blueprint
            {
                BlueprintSetIdProvider = element.SelectTextContent("Provider"),
                BlueprintSetIdProduct = element.SelectTextContent("Product"),
                BlueprintId = blueprintId,
            });
        }

        return blueprints;
    }

    private static HashSet<Blueprint> ReadSerz(byte[] data, PlacingElements placing)
    {
        var reader = new SerzReader(data);
        var blueprints = new HashSet<Blueprint>();
        var depth = 0;
        var openPlacingElements = 0;
        var blueprintDepth = -1;
        string? provider = null;
        string? product = null;
        string? blueprintId = null;

        while (reader.Read())
        {
            var isInsideBlueprint = blueprintDepth >= 0;

            switch (reader.Kind)
            {
                case SerzNodeKind.Open:
                    depth++;

                    if (placing.IsPlacing(reader.Name))
                    {
                        openPlacingElements++;
                    }

                    var startsBlueprint = !isInsideBlueprint
                        && openPlacingElements > 0
                        && reader.Name == BlueprintIdName;

                    if (startsBlueprint)
                    {
                        blueprintDepth = depth;
                        provider = null;
                        product = null;
                        blueprintId = null;
                    }

                    break;
                case SerzNodeKind.Close:
                    var endsBlueprint = depth == blueprintDepth;
                    var hasBlueprintId = !string.IsNullOrWhiteSpace(blueprintId);

                    if (endsBlueprint && hasBlueprintId)
                    {
                        blueprints.Add(new Blueprint
                        {
                            BlueprintSetIdProvider = provider ?? string.Empty,
                            BlueprintSetIdProduct = product ?? string.Empty,
                            BlueprintId = blueprintId!,
                        });
                    }

                    if (endsBlueprint)
                    {
                        blueprintDepth = -1;
                    }

                    if (placing.IsPlacing(reader.Name))
                    {
                        openPlacingElements--;
                    }

                    depth--;
                    break;
                case SerzNodeKind.Value when isInsideBlueprint:
                    // The first of each is kept, as reading the first matching element from the XML did.
                    switch (reader.Name)
                    {
                        case "Provider":
                            provider ??= Clean(reader.Value);
                            break;
                        case "Product":
                            product ??= Clean(reader.Value);
                            break;
                        case "BlueprintID":
                            blueprintId ??= Clean(reader.Value);
                            break;
                    }

                    break;
            }
        }

        return blueprints;
    }

    private static string Clean(string value)
    {
        return value.Trim().ReplaceLineEndings(string.Empty);
    }
}
