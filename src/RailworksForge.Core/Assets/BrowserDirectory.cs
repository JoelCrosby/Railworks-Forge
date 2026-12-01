using RailworksForge.Core.Content;

namespace RailworksForge.Core.Assets;

public class BrowserDirectory
{
    private List<BrowserDirectory>? _subfolders;

    public List<BrowserDirectory> Subfolders => _subfolders ??= GetVehicleDirectories();

    public string Name { get; }
    public string SearchIndex { get; }
    public AssetDirectory AssetDirectory { get; }

    public ContentOrigin Origin { get; init; } = ContentOrigin.None;

    private IContentOriginService Origins { get; }

    private Func<ProductDirectory, bool> ChildPredicate { get; }

    public BrowserDirectory(
        AssetDirectory baseDirectory,
        Func<ProductDirectory, bool> childPredicate,
        IContentOriginService origins)
    {
        Origins = origins;
        AssetDirectory = baseDirectory;
        Name = baseDirectory.Name;
        ChildPredicate = childPredicate;
        SearchIndex = baseDirectory.Name.ToLowerInvariant();
    }

    private List<BrowserDirectory> GetVehicleDirectories()
    {
        if (AssetDirectory is ProviderDirectory providerDirectory)
        {
            return providerDirectory.Products
                .Where(ChildPredicate)
                .Select(product => new BrowserDirectory(product, ChildPredicate, Origins)
                {
                    Origin = Origins.ForProduct(Name, product.Name),
                })
                .ToList();
        }

        return [];
    }

    public static List<BrowserDirectory> ViewAllBrowser(IContentOriginService origins)
    {
        var database = AssetDatabase.Load();

        return database.ProviderDirectories
            .Select(e => new BrowserDirectory(e, _ => true, origins))
            .ToList();
    }
}
