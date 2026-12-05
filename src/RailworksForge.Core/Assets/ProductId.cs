namespace RailworksForge.Core.Assets;

// The game matches provider and product folder names case-insensitively, so two spellings are one product.
public sealed record ProductId
{
    public required string Provider { get; init; }

    public required string Product { get; init; }

    public bool Equals(ProductId? other)
    {
        return other is not null
            && string.Equals(Provider, other.Provider, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Product, other.Product, StringComparison.OrdinalIgnoreCase);
    }

    public override int GetHashCode()
    {
        var comparer = StringComparer.OrdinalIgnoreCase;

        return HashCode.Combine(comparer.GetHashCode(Provider), comparer.GetHashCode(Product));
    }

    public override string ToString()
    {
        return $@"{Provider}\{Product}";
    }
}
