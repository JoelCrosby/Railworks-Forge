using System.Globalization;

using AngleSharp.Dom;

namespace RailworksForge.Core.Common;

// Serz documents link objects by d:id, so a new or copied element needs an id no other element in the document has.
public sealed class EntityIds
{
    private const int MinimumId = 100000000;
    private const int MaximumId = 999999999;

    private readonly HashSet<int> _used;

    private EntityIds(HashSet<int> used)
    {
        _used = used;
    }

    public static EntityIds InUse(IDocument document)
    {
        var used = new HashSet<int>();

        if (document.DocumentElement is not { } root)
        {
            return new EntityIds(used);
        }

        foreach (var element in root.DescendantsAndSelf<IElement>())
        {
            var hasId = int.TryParse(element.GetAttribute("d:id"), NumberStyles.None, CultureInfo.InvariantCulture, out var id);

            if (hasId)
            {
                used.Add(id);
            }
        }

        return new EntityIds(used);
    }

    public int Next()
    {
        while (true)
        {
            var candidate = Random.Shared.Next(MinimumId, MaximumId);

            if (_used.Add(candidate))
            {
                return candidate;
            }
        }
    }

    public void SetNewId(IElement element)
    {
        var id = Next().ToString(CultureInfo.InvariantCulture);

        element.RemoveAttribute("d:id");
        element.SetAttribute(Utilities.NS, "d:id", id);
    }

    // Every id under the root is replaced, including ones copied from another vehicle along with its elements.
    public void ReassignAll(IElement root)
    {
        var elementsWithIds = root
            .DescendantsAndSelf<IElement>()
            .Where(element => element.HasAttribute("d:id"))
            .ToList();

        foreach (var element in elementsWithIds)
        {
            SetNewId(element);
        }
    }
}
