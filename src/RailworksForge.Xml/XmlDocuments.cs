using System.Xml;
using System.Xml.Linq;

namespace RailworksForge.Xml;

public static class XmlDocuments
{
    // CheckCharacters is off so character references to forbidden characters, such as &#0;, are still accepted.
    // IgnoreWhitespace stops a string being allocated for the indentation between every pair of elements.
    private static readonly XmlReaderSettings Settings = new()
    {
        CheckCharacters = false,
        DtdProcessing = DtdProcessing.Ignore,
        IgnoreWhitespace = true,
    };

    public static XDocument Parse(string source)
    {
        return Load(new StringReader(source));
    }

    public static XDocument Parse(Stream source)
    {
        return Load(new StreamReader(source, leaveOpen: true));
    }

    private static XDocument Load(TextReader source)
    {
        using var cleaned = new XmlCleaningReader(source);
        using var reader = XmlReader.Create(cleaned, Settings);

        return XDocument.Load(reader);
    }
}
