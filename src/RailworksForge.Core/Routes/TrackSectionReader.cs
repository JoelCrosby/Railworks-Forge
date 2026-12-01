using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Serialization;

namespace RailworksForge.Core.Routes;

// Reads a track blueprint's name straight from its binary, so listing a product's tracks converts nothing to XML
// and writes nothing to the cache.
internal static class TrackSectionReader
{
    private const string TrackSectionName = "cTrackSectionBlueprint";

    private const string LocalisedStringName = "Localisation::cUserLocalisedString";

    // The localised string's key is an id rather than text, so it is never shown as a name.
    private const string LocalisedKeyName = "Key";

    // Returns null when the blueprint is not a track section, which track folders also hold (scenery, loft and
    // signal blueprints). Only the first length bytes are read, so a pooled buffer can be passed as it is.
    public static string? ReadName(byte[] data, int length)
    {
        var isSerz = data.AsSpan(0, length).StartsWith("SERZ"u8);

        return isSerz ? ReadSerzName(data, length) : ReadXmlName(data, length);
    }

    // Some blueprints are saved as XML text under a .bin name, which the game loads all the same.
    private static string? ReadXmlName(byte[] data, int length)
    {
        using var stream = new MemoryStream(data, 0, length, writable: false);
        using var document = XmlParser.ParseDocument(stream);

        if (document.QuerySelector(TrackSectionName) is not {} trackSection)
        {
            return null;
        }

        var displayName = trackSection.SelectLocalisedStringContent("DisplayName");

        return string.IsNullOrEmpty(displayName) ? document.SelectTextContent("Name") : displayName;
    }

    // The display name is the first language with any text, as the game falls back to it when the player's language
    // is missing. A blueprint without one is named by its first Name value.
    private static string? ReadSerzName(byte[] data, int length)
    {
        var reader = new SerzReader(data, length);
        var depth = 0;
        var trackSectionDepth = -1;
        var displayNameDepth = -1;
        var localisedDepth = -1;
        string? name = null;

        while (reader.Read())
        {
            switch (reader.Kind)
            {
                case SerzNodeKind.Open:
                    depth++;

                    if (trackSectionDepth < 0 && reader.Name == TrackSectionName)
                    {
                        trackSectionDepth = depth;
                    }
                    else if (trackSectionDepth >= 0 && displayNameDepth < 0 && depth == trackSectionDepth + 1 && reader.Name == "DisplayName")
                    {
                        displayNameDepth = depth;
                    }
                    else if (displayNameDepth >= 0 && localisedDepth < 0 && depth == displayNameDepth + 1 && reader.Name == LocalisedStringName)
                    {
                        localisedDepth = depth;
                    }

                    break;
                case SerzNodeKind.Close:
                    if (depth == localisedDepth)
                    {
                        localisedDepth = -2;
                    }

                    depth--;
                    break;
                case SerzNodeKind.Value:
                    var isLanguage = localisedDepth >= 0
                        && depth == localisedDepth
                        && reader.Name != LocalisedKeyName
                        && !string.IsNullOrWhiteSpace(reader.Value);

                    if (isLanguage)
                    {
                        return Clean(reader.Value);
                    }

                    if (name is null && reader.Name == "Name")
                    {
                        name = Clean(reader.Value);
                    }

                    break;
            }
        }

        if (trackSectionDepth < 0)
        {
            return null;
        }

        return name ?? string.Empty;
    }

    private static string Clean(string value)
    {
        return value.Trim().ReplaceLineEndings(string.Empty);
    }
}
