using AngleSharp.Dom;

using RailworksForge.Core.Common;

namespace RailworksForge.Core.Vehicles;

// Collected once per edit, since walking a large scenario for every generated vehicle is slow.
public sealed class VehicleGeneration
{
    private VehicleGeneration(IDocument document, EntityIds ids, VehicleNumbers numbers)
    {
        Document = document;
        Ids = ids;
        Numbers = numbers;
    }

    public IDocument Document { get; }

    public EntityIds Ids { get; }

    public VehicleNumbers Numbers { get; }

    public static VehicleGeneration For(IDocument document)
    {
        var ids = EntityIds.InUse(document);
        var numbers = VehicleNumbers.InUse(document);

        return new VehicleGeneration(document, ids, numbers);
    }
}

// Counted rather than a set, as wagons often share a number and removing one must leave the others counted.
public sealed class VehicleNumbers
{
    private readonly Dictionary<string, int> _counts;

    private VehicleNumbers(Dictionary<string, int> counts)
    {
        _counts = counts;
    }

    public static VehicleNumbers InUse(IDocument document)
    {
        var numbers = new VehicleNumbers(new Dictionary<string, int>(StringComparer.Ordinal));

        foreach (var element in document.QuerySelectorAll("RailVehicles cOwnedEntity UniqueNumber"))
        {
            numbers.Add(element.TextContent);
        }

        return numbers;
    }

    public bool Contains(string number)
    {
        return _counts.ContainsKey(number);
    }

    public void Add(string number)
    {
        _counts[number] = _counts.GetValueOrDefault(number) + 1;
    }

    public void Release(string number)
    {
        if (!_counts.TryGetValue(number, out var count))
        {
            return;
        }

        if (count > 1)
        {
            _counts[number] = count - 1;
        }
        else
        {
            _counts.Remove(number);
        }
    }
}
