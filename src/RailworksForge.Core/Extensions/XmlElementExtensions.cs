using System.Collections.Concurrent;
using System.Globalization;
using System.Xml.Linq;

using RailworksForge.Xml;

namespace RailworksForge.Core.Extensions;

public static class XmlElementExtensions
{
    private const string LocalisedStringName = "Localisation-cUserLocalisedString";

    private static readonly ConcurrentDictionary<string, string> LocalisedSelectors = new();

    // The first language with any text, as the game falls back to it when the player's language is missing.
    public static string SelectLocalisedStringContent(this XContainer container, string selector)
    {
        var localisedSelector = LocalisedSelectors.GetOrAdd(selector, static name => $"{name} {LocalisedStringName}");
        var localised = container.QuerySelector(localisedSelector);

        if (localised is null)
        {
            return string.Empty;
        }

        foreach (var slot in localised.Elements())
        {
            if (!string.IsNullOrWhiteSpace(slot.Value))
            {
                return slot.SelectTextContent();
            }
        }

        return string.Empty;
    }

    // Read from a direct child, since nested elements in a properties file can share a top-level field's name.
    public static ulong ReadUnsignedLong(this XElement root, string name)
    {
        ReadOnlySpan<char> text = root.Element(name)?.Value;

        _ = ulong.TryParse(text.Trim(), CultureInfo.InvariantCulture, out var value);

        return value;
    }
}
