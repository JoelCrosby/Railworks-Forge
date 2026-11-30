using System.Xml.Linq;

namespace RailworksForge.Xml;

// The tree is walked through its sibling and parent links rather than Descendants(), so a search allocates nothing.
public static class XmlSelectors
{
    public static XElement? QuerySelector(this XContainer container, string selector)
    {
        var parsed = XmlSelector.Get(selector);

        for (var element = FirstChildElement(container); element is not null; element = NextElement(element, container))
        {
            if (parsed.Matches(element))
            {
                return element;
            }
        }

        return null;
    }

    // The selector is parsed here rather than in the iterator, so an unsupported one throws when called.
    public static IEnumerable<XElement> QuerySelectorAll(this XContainer container, string selector)
    {
        var parsed = XmlSelector.Get(selector);

        return EnumerateMatches(container, parsed);
    }

    public static string SelectTextContent(this XContainer container, string selector)
    {
        return container.QuerySelector(selector).SelectTextContent();
    }

    public static string SelectTextContent(this XElement? element)
    {
        return element?.Value.Trim().ReplaceLineEndings(string.Empty) ?? string.Empty;
    }

    private static IEnumerable<XElement> EnumerateMatches(XContainer container, XmlSelector selector)
    {
        for (var element = FirstChildElement(container); element is not null; element = NextElement(element, container))
        {
            if (selector.Matches(element))
            {
                yield return element;
            }
        }
    }

    // Document order, staying within the container's descendants.
    private static XElement? NextElement(XElement current, XContainer container)
    {
        if (FirstChildElement(current) is {} child)
        {
            return child;
        }

        for (XElement? element = current; element is not null; element = element.Parent)
        {
            var isBackAtContainer = ReferenceEquals(element, container);

            if (isBackAtContainer)
            {
                return null;
            }

            if (NextSiblingElement(element) is {} sibling)
            {
                return sibling;
            }
        }

        return null;
    }

    // FirstNode on a text-only element converts its text into an XText node, after which every read of Value builds
    // a new string, so text-only elements are recognised without touching it.
    private static XElement? FirstChildElement(XContainer container)
    {
        if (container is XElement { HasElements: false })
        {
            return null;
        }

        for (var node = container.FirstNode; node is not null; node = node.NextNode)
        {
            if (node is XElement element)
            {
                return element;
            }
        }

        return null;
    }

    private static XElement? NextSiblingElement(XNode node)
    {
        for (var next = node.NextNode; next is not null; next = next.NextNode)
        {
            if (next is XElement element)
            {
                return element;
            }
        }

        return null;
    }
}
