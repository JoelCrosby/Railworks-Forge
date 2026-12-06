using System.Runtime.CompilerServices;

using AngleSharp.Dom;
using AngleSharp.Xml.Parser;

using RailworksForge.Core.Exceptions;

namespace RailworksForge.Core.Common;

public class XmlParser
{
    private static readonly XmlParserOptions Options = new()
    {
        IsSuppressingErrors = true,
    };

    private static readonly XmlParserOptions StrictOptions = new()
    {
        IsSuppressingErrors = false,
    };

    private static readonly ConditionalWeakTable<IDocument, string> MalformedDocuments = new();

    // Parsed leniently so a slightly broken file can still be viewed, but marked so saving it is refused: the lenient
    // parse may have dropped everything after the error, and writing it back would lose that from the file.
    public static async Task<IDocument> ParseEditableDocumentAsync(string source, string sourceName)
    {
        var document = await new AngleSharp.Xml.Parser.XmlParser(Options).ParseDocumentAsync(source);

        if (FindStrictError(source, sourceName) is { } error)
        {
            MalformedDocuments.AddOrUpdate(document, error);
        }

        return document;
    }

    public static void ThrowIfMalformed(IDocument document)
    {
        if (MalformedDocuments.TryGetValue(document, out var error))
        {
            throw new XmlException(error);
        }
    }

    // A copy of a malformed document is just as unsafe to save.
    public static IDocument Copy(IDocument document)
    {
        var copy = (IDocument)document.Clone(true);

        if (MalformedDocuments.TryGetValue(document, out var error))
        {
            MalformedDocuments.AddOrUpdate(copy, error);
        }

        return copy;
    }

    private static string? FindStrictError(string source, string sourceName)
    {
        try
        {
            new AngleSharp.Xml.Parser.XmlParser(StrictOptions).ParseDocument(source);

            return null;
        }
        catch (XmlParseException exception)
        {
            var position = exception.Position;

            return $"{sourceName} is not valid XML (line {position.Line}, column {position.Column}), so it can't be saved.";
        }
    }

    public static IDocument ParseDocument(string source)
    {
        return new AngleSharp.Xml.Parser.XmlParser(Options).ParseDocument(source);
    }

    public static IDocument ParseDocument(Stream source)
    {
        return new AngleSharp.Xml.Parser.XmlParser(Options).ParseDocument(source);
    }

    public static async Task<IDocument> ParseDocumentAsync(string source, CancellationToken cancellationToken = default)
    {
        var document = await new AngleSharp.Xml.Parser.XmlParser(Options).ParseDocumentAsync(source, cancellationToken);

        return document;
    }

    public static async Task<IDocument> ParseDocumentAsync(Stream source, CancellationToken cancellationToken = default)
    {
        var document = await new AngleSharp.Xml.Parser.XmlParser(Options).ParseDocumentAsync(source, cancellationToken);

        return document;
    }

    // Read from the file as bytes, so the encoding its XML declaration names is honoured.
    public static async Task<IDocument> ParseFileAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var file = File.OpenRead(path);
        var document = await ParseDocumentAsync(file, cancellationToken);

        XmlException.ThrowIfNotExists(document, path);

        return document;
    }
}
