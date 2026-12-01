using System.Globalization;
using System.Text;

using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Xml;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Exceptions;

namespace RailworksForge.Core.Extensions;

public static class AngleSharpExtensions
{
    public static string SelectTextContent(this IElement? node)
    {
        return node?.Text().Trim().ReplaceLineEndings(string.Empty) ?? string.Empty;
    }

    public static string SelectTextContent(this IElement node, string selector)
    {
        return node.QuerySelector(selector)?.Text().Trim().ReplaceLineEndings(string.Empty) ?? string.Empty;
    }

    public static string SelectTextContent(this IDocument document, string selector)
    {
        return document.DocumentElement.SelectTextContent(selector);
    }

    public static int SelectInteger(this IDocument document, string selector)
    {
        _ = int.TryParse(document.SelectTextContent(selector), out var value);

        return value;
    }

    public static int SelectInteger(this IElement document, string selector)
    {
        _ = int.TryParse(document.SelectTextContent(selector), out var value);

        return value;
    }

    public static string SelectLocalisedStringContent(this IElement node, string selector)
    {
        var localisedSelector = $"{selector} Localisation-cUserLocalisedString";
        var localisationElement = node.QuerySelector(localisedSelector);

        if (localisationElement is null) return string.Empty;

        return localisationElement
            .Children
            .FirstOrDefault(child => string.IsNullOrWhiteSpace(child.TextContent) is false)?
            .Text()
            .Trim()
            .ReplaceLineEndings(string.Empty) ?? string.Empty;
    }

    public static string SelectLocalisedStringContent(this IDocument document, string selector)
    {
        return SelectLocalisedStringContent(document.DocumentElement, selector);
    }

    public static IElement? QueryByTextContent(this IHtmlCollection<IElement> elements, string selector, string key)
    {
        return elements.FirstOrDefault(el => el.SelectTextContent(selector) == key);
    }

    public static async Task ToXmlAsync(this IDocument document, string path)
    {
        var text = document.ToHtml(new XmlMarkupFormatter
        {
            IsAlwaysSelfClosing = false,
        });

        const string xmlTag = """<?xml version="1.0" encoding="utf-8"?>""";
        var output = new StringBuilder(xmlTag).Append(Environment.NewLine).Append(text).ToString();

        await File.WriteAllTextAsync(path, output);
    }

    public static void SetTextContent(this IElement element, string text)
    {
        var isEmpty = element.ChildNodes.Length is 0;
        var hasTextContent = element.ChildNodes.Length is 1 && element.FirstChild?.NodeType is NodeType.Text;

        if (isEmpty || hasTextContent)
        {
            element.TextContent = text;
        }
        else
        {
            XmlException.ThrowInvalidNode(element, "failed to set text content as node does not contain only text");
        }
    }

    public static void UpdateTextElement(this IElement element, string selector, string text)
    {
        if (element.QuerySelector(selector) is {} selectedElement)
        {
            selectedElement.SetTextContent(text);
        }
    }

    public static IElement CreateXmlElement(this IDocument document, string selector)
    {
        if (document is not Document doc)
        {
            throw new Exception("cannot create xml element, invalid document");
        }

        return new HtmlElement(doc, selector);
    }

    public static void UpdateBlueprintSetCollection(this IDocument document, Blueprint blueprint, string tagSelector)
    {
        if (document.QuerySelector(tagSelector) is not {} collectionElement)
        {
            return;
        }

        var isAlreadyListed = collectionElement
            .QuerySelectorAll("iBlueprintLibrary-cBlueprintSetID")
            .Any(set => IsSameBlueprintSet(set, blueprint));

        if (isAlreadyListed)
        {
            return;
        }

        var entryId = EntityIds.InUse(document).Next();
        var setElement = CreateBlueprintSetElement(document, blueprint, entryId);

        collectionElement.AppendChild(setElement);
    }

    private static bool IsSameBlueprintSet(IElement set, Blueprint blueprint)
    {
        var provider = set.SelectTextContent("Provider");
        var product = set.SelectTextContent("Product");
        var isSameProvider = string.Equals(provider, blueprint.BlueprintSetIdProvider, StringComparison.OrdinalIgnoreCase);
        var isSameProduct = string.Equals(product, blueprint.BlueprintSetIdProduct, StringComparison.OrdinalIgnoreCase);

        return isSameProvider && isSameProduct;
    }

    private static IElement CreateBlueprintSetElement(this IDocument document, Blueprint blueprint, int entryId)
    {
        var setElement = document.CreateXmlElement("iBlueprintLibrary-cBlueprintSetID");
        setElement.SetAttribute(Utilities.NS, "d:id", entryId.ToString(CultureInfo.InvariantCulture));

        var providerElement = document.CreateXmlElement("Provider");
        providerElement.SetAttribute(Utilities.NS, "d:type", "cDeltaString");
        providerElement.SetTextContent(blueprint.BlueprintSetIdProvider);

        var productElement = document.CreateXmlElement("Product");
        productElement.SetAttribute(Utilities.NS, "d:type", "cDeltaString");
        productElement.SetTextContent(blueprint.BlueprintSetIdProduct);

        setElement.AppendChild(providerElement);
        setElement.AppendChild(productElement);

        return setElement;
    }
}
