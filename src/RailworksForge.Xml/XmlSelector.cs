using System.Buffers;
using System.Collections.Concurrent;
using System.Xml.Linq;

namespace RailworksForge.Xml;

// A subset of CSS selectors: element names joined by descendant (" ") or child (">") combinators, and lists of those
// separated by ",". Anything else throws rather than silently matching nothing. As in CSS, the ancestors a match
// depends on may lie outside the element searched from.
internal sealed class XmlSelector
{
    private static readonly ConcurrentDictionary<string, XmlSelector> Parsed = new();

    private static readonly SearchValues<char> NameCharacters =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-");

    private readonly Step[][] _alternatives;

    private XmlSelector(Step[][] alternatives)
    {
        _alternatives = alternatives;
    }

    public static XmlSelector Get(string selector)
    {
        return Parsed.GetOrAdd(selector, Parse);
    }

    public bool Matches(XElement element)
    {
        foreach (var steps in _alternatives)
        {
            if (Matches(element, steps))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Matches(XElement element, ReadOnlySpan<Step> steps)
    {
        var step = steps[^1];

        if (element.Name != step.Name)
        {
            return false;
        }

        var previousSteps = steps[..^1];

        if (previousSteps.IsEmpty)
        {
            return true;
        }

        if (step.IsChildOfPrevious)
        {
            return element.Parent is {} parent && Matches(parent, previousSteps);
        }

        for (var ancestor = element.Parent; ancestor is not null; ancestor = ancestor.Parent)
        {
            if (Matches(ancestor, previousSteps))
            {
                return true;
            }
        }

        return false;
    }

    private static XmlSelector Parse(string selector)
    {
        var alternatives = selector
            .Split(',')
            .Select(alternative => ParseSteps(selector, alternative))
            .ToArray();

        return new XmlSelector(alternatives);
    }

    private static Step[] ParseSteps(string selector, string alternative)
    {
        var tokens = alternative
            .Replace(">", " > ")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var steps = new List<Step>();
        var isChildOfPrevious = false;

        foreach (var token in tokens)
        {
            var isMisplacedCombinator = token is ">" && (steps.Count == 0 || isChildOfPrevious);

            if (isMisplacedCombinator)
            {
                throw Unsupported(selector);
            }

            if (token is ">")
            {
                isChildOfPrevious = true;
                continue;
            }

            if (!IsElementName(token))
            {
                throw Unsupported(selector);
            }

            steps.Add(new Step(XName.Get(token), isChildOfPrevious));
            isChildOfPrevious = false;
        }

        var isIncomplete = steps.Count == 0 || isChildOfPrevious;

        if (isIncomplete)
        {
            throw Unsupported(selector);
        }

        return steps.ToArray();
    }

    private static bool IsElementName(string token)
    {
        var startsWithLetter = char.IsAsciiLetter(token[0]) || token[0] is '_';
        var hasOnlyNameCharacters = !token.AsSpan().ContainsAnyExcept(NameCharacters);

        return startsWithLetter && hasOnlyNameCharacters;
    }

    private static NotSupportedException Unsupported(string selector)
    {
        return new NotSupportedException($"Unsupported selector \"{selector}\": use names joined by ' ', '>' or ','");
    }

    private readonly record struct Step(XName Name, bool IsChildOfPrevious);
}
