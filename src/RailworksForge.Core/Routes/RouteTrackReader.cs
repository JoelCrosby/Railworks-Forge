using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Serialization;

namespace RailworksForge.Core.Routes;

// Reads the track blueprint of each section in a route's Tracks.bin straight from the binary. Converting a large
// route's track network to XML and parsing it takes seconds and hundreds of megabytes, only to read a few strings.
// Only a section's own BlueprintID is read: its SecondaryBlueprintID and the junction levers placed along it are
// not what replacing tracks changes.
internal static class RouteTrackReader
{
    private const string SectionName = "Network::cSectionGenericProperties";

    private const string BlueprintIdName = "iBlueprintLibrary::cAbsoluteBlueprintID";

    // Each section in turn, so a blueprint laid on many sections is returned that many times.
    public static IEnumerable<Blueprint> Enumerate(byte[] data)
    {
        var isSerz = data.AsSpan().StartsWith("SERZ"u8);

        return isSerz ? EnumerateSerz(data) : EnumerateXml(data);
    }

    // Some routes ship files saved as XML text under a .bin name, which the game loads all the same.
    private static IEnumerable<Blueprint> EnumerateXml(byte[] data)
    {
        using var stream = new MemoryStream(data, writable: false);
        using var document = XmlParser.ParseDocument(stream);

        foreach (var element in document.QuerySelectorAll("Network-cSectionGenericProperties > BlueprintID"))
        {
            var blueprintId = element.SelectTextContent("BlueprintID");

            if (string.IsNullOrEmpty(blueprintId))
            {
                continue;
            }

            yield return new Blueprint
            {
                BlueprintId = blueprintId,
                BlueprintSetIdProduct = element.SelectTextContent("Product"),
                BlueprintSetIdProvider = element.SelectTextContent("Provider"),
            };
        }
    }

    private static IEnumerable<Blueprint> EnumerateSerz(byte[] data)
    {
        var reader = new SerzReader(data);
        var depth = 0;
        var sectionDepth = -1;
        var primaryDepth = -1;
        var blueprintDepth = -1;
        string? provider = null;
        string? product = null;
        string? blueprintId = null;

        while (reader.Read())
        {
            switch (reader.Kind)
            {
                case SerzNodeKind.Open:
                    depth++;

                    if (reader.Name == SectionName)
                    {
                        sectionDepth = depth;
                    }
                    else if (sectionDepth >= 0 && depth == sectionDepth + 1 && reader.Name == "BlueprintID")
                    {
                        primaryDepth = depth;
                    }
                    else if (primaryDepth >= 0 && depth == primaryDepth + 1 && reader.Name == BlueprintIdName)
                    {
                        blueprintDepth = depth;
                        provider = null;
                        product = null;
                        blueprintId = null;
                    }

                    break;
                case SerzNodeKind.Close:
                    if (depth == blueprintDepth)
                    {
                        blueprintDepth = -1;

                        if (!string.IsNullOrEmpty(blueprintId))
                        {
                            yield return new Blueprint
                            {
                                BlueprintId = blueprintId,
                                BlueprintSetIdProduct = product ?? string.Empty,
                                BlueprintSetIdProvider = provider ?? string.Empty,
                            };
                        }
                    }
                    else if (depth == primaryDepth)
                    {
                        primaryDepth = -1;
                    }
                    else if (depth == sectionDepth)
                    {
                        sectionDepth = -1;
                    }

                    depth--;
                    break;
                case SerzNodeKind.Value when blueprintDepth >= 0:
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
    }

    private static string Clean(string value)
    {
        return value.Trim().ReplaceLineEndings(string.Empty);
    }
}
