using System.Collections.Concurrent;

using RailworksForge.Core.Common;

namespace RailworksForge.Core.Assets;

// A product counts as installed when its folder is under Assets. Each folder is looked up once per check, and a new
// instance per check means content installed or removed since is never answered from an old lookup. A product
// without a provider and product name is never installed, as the folder looked up would be Assets itself.
internal sealed class InstalledProducts
{
    private readonly ConcurrentDictionary<ProductId, bool> _products = new();

    public bool Contains(ProductId product)
    {
        var hasProductName = product.Provider.Length > 0 && product.Product.Length > 0;

        return hasProductName && _products.GetOrAdd(product, static product => IsInstalled(product));
    }

    private static bool IsInstalled(ProductId product)
    {
        var productPath = Path.Join(Paths.GetAssetsDirectory(), product.Provider, product.Product);

        return Paths.GetActualPathFromInsensitive(productPath) is not null;
    }
}
