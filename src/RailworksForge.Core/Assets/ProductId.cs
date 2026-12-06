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

    // The same matching for a provider and product name pair, for keys looked up once per blueprint without
    // creating a ProductId each time.
    public static readonly IEqualityComparer<(string Provider, string Product)> NameComparer = new NamePairComparer();

    private sealed class NamePairComparer : IEqualityComparer<(string Provider, string Product)>
    {
        public bool Equals((string Provider, string Product) x, (string Provider, string Product) y)
        {
            var sameProvider = string.Equals(x.Provider, y.Provider, StringComparison.OrdinalIgnoreCase);
            var sameProduct = string.Equals(x.Product, y.Product, StringComparison.OrdinalIgnoreCase);

            return sameProvider && sameProduct;
        }

        public int GetHashCode((string Provider, string Product) key)
        {
            var comparer = StringComparer.OrdinalIgnoreCase;

            return HashCode.Combine(comparer.GetHashCode(key.Provider), comparer.GetHashCode(key.Product));
        }
    }
}
