using AngleSharp.Dom;

using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;

namespace RailworksForge.Core.Routes;

public static class RouteWriter
{
    // Written loose beside a packed route's archive, which the game prefers over the archived copy.
    public static async Task WritePropertiesDocument(Route route, IDocument document)
    {
        XmlParser.ThrowIfMalformed(document);

        using var staged = new StagedFiles();

        await StagePropertiesDocument(staged, route, document);

        staged.Commit();
    }

    internal static Task StagePropertiesDocument(StagedFiles staged, Route route, IDocument document)
    {
        return document.ToXmlAsync(staged.Stage(route.LoosePropertiesPath));
    }
}
