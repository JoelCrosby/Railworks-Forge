using System.Text;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;

namespace RailworksForge.Core.Tests;

public sealed class BrowserDirectoryTests
{
    private const string CatalogueJson = """
        {
            "addOns": [
                {
                    "id": 222585,
                    "title": "Class 66 Pack",
                    "providedBPSets": [{ "provider": "DTG", "product": "Class66Pack01" }]
                }
            ]
        }
        """;

    [Fact]
    public void Subfolders_GiveEachProductItsOrigin()
    {
        var origins = new ContentOriginService(ParseCatalogue);
        var provider = new ProviderDirectory
        {
            Name = "DTG",
            Path = "/assets/DTG",
            Products = [Product("Class66Pack01"), Product("SignalPack")],
        };
        var directory = new BrowserDirectory(provider, _ => true, origins);

        var products = directory.Subfolders;

        Assert.Equal(222585, products.Single(product => product.Name == "Class66Pack01").Origin.SteamAppId);
        Assert.Equal(ContentSource.None, products.Single(product => product.Name == "SignalPack").Origin.Source);
        Assert.Equal(ContentSource.None, directory.Origin.Source);
    }

    private static ProductDirectory Product(string name)
    {
        return new ProductDirectory
        {
            Name = name,
            Path = $"/assets/DTG/{name}",
            ContainsRailVehicles = true,
            ContainsPreloadData = false,
        };
    }

    private static SteamDlcCatalogue ParseCatalogue()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(CatalogueJson));

        return SteamDlcCatalogue.Parse(stream);
    }
}
