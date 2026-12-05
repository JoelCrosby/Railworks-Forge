namespace RailworksForge.Core.Assets;

// The game matches blueprint paths without regard to case or slash direction, so files found on disk, in archives and
// in scenarios are compared the same way. Blueprint's own equality stays exact, as it is used to match the text stored
// in route files.
public sealed class BlueprintComparer : IEqualityComparer<Blueprint>
{
    public static readonly BlueprintComparer IgnoreCase = new();

    public bool Equals(Blueprint? x, Blueprint? y)
    {
        if (ReferenceEquals(x, y))
        {
            return true;
        }

        if (x is null || y is null)
        {
            return false;
        }

        var sameProvider = x.BlueprintSetIdProvider.Equals(
            y.BlueprintSetIdProvider,
            StringComparison.OrdinalIgnoreCase);
        var sameProduct = x.BlueprintSetIdProduct.Equals(y.BlueprintSetIdProduct, StringComparison.OrdinalIgnoreCase);

        return sameProvider && sameProduct && PathsEqual(x.BlueprintId, y.BlueprintId);
    }

    public int GetHashCode(Blueprint blueprint)
    {
        var hash = new HashCode();

        hash.Add(blueprint.BlueprintSetIdProvider, StringComparer.OrdinalIgnoreCase);
        hash.Add(blueprint.BlueprintSetIdProduct, StringComparer.OrdinalIgnoreCase);

        foreach (var character in blueprint.BlueprintId)
        {
            hash.Add(Normalise(character));
        }

        return hash.ToHashCode();
    }

    private static bool PathsEqual(ReadOnlySpan<char> first, ReadOnlySpan<char> second)
    {
        if (first.Length != second.Length)
        {
            return false;
        }

        for (var index = 0; index < first.Length; index++)
        {
            if (Normalise(first[index]) != Normalise(second[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static char Normalise(char character)
    {
        return character is '/' ? '\\' : char.ToUpperInvariant(character);
    }
}
