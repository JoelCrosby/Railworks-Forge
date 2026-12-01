namespace RailworksForge.Core.Assets;

// The game matches blueprint paths without regard to case, so files found on disk and in archives are compared the
// same way. Blueprint's own equality stays exact, as it is used to match the text stored in route files.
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

        return string.Equals(x.BlueprintId, y.BlueprintId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.BlueprintSetIdProvider, y.BlueprintSetIdProvider, StringComparison.OrdinalIgnoreCase)
            && string.Equals(x.BlueprintSetIdProduct, y.BlueprintSetIdProduct, StringComparison.OrdinalIgnoreCase);
    }

    public int GetHashCode(Blueprint blueprint)
    {
        return HashCode.Combine(
            StringComparer.OrdinalIgnoreCase.GetHashCode(blueprint.BlueprintId),
            StringComparer.OrdinalIgnoreCase.GetHashCode(blueprint.BlueprintSetIdProvider),
            StringComparer.OrdinalIgnoreCase.GetHashCode(blueprint.BlueprintSetIdProduct));
    }
}
