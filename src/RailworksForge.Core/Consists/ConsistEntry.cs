using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;

namespace RailworksForge.Core.Consists;

public class ConsistEntry
{
    public required Blueprint Blueprint { get; init; }

    public required bool Flipped { get; init; }

    public Blueprint? Reskin { get; init; }

    private string BinaryXmlPath => Blueprint.BinaryPath + ".xml";

    private IDocument? _xmlDocument;

    // Supplies the blueprint up front, so the entry is used without reading the blueprint from the game folder.
    internal IDocument? Document
    {
        init => _xmlDocument = value;
    }

    public async Task<IDocument> GetXmlDocument()
    {
        if (_xmlDocument is not null)
        {
            return _xmlDocument;
        }

        var looseXmlPath = Paths.GetActualPathFromInsensitive(BinaryXmlPath);

        _xmlDocument = looseXmlPath is not null
            ? await XmlParser.ParseFileAsync(looseXmlPath)
            : await Blueprint.GetXmlDocument();

        return _xmlDocument;
    }
}
