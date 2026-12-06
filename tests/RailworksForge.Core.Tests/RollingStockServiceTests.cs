using RailworksForge.Core.Assets;
using RailworksForge.Core.Serialization;
using RailworksForge.Core.Vehicles;
using RailworksForge.Core.Tests.Support;

namespace RailworksForge.Core.Tests;

public class RollingStockServiceTests
{
    [Fact]
    public async Task GetAvailableStock_IgnoresMalformedTrackRulesBeforeConversion()
    {
        var directory = Directory.CreateTempSubdirectory("railworks-stock-");

        try
        {
            var inputPath = Path.Join(directory.FullName, "TrackRules.bin");
            File.WriteAllBytes(inputPath, TestResources.ReadBytes("SerzDuplicateClose.bin"));

            Assert.Throws<InvalidDataException>(() => SerzInternal.Convert(inputPath));
            var product = new ProductDirectory
            {
                Name = "Test product",
                Path = directory.FullName,
                ContainsRailVehicles = false,
                ContainsPreloadData = false,
            };
            var results = await new RollingStockService().GetAvailableStock(product, CancellationToken.None);

            Assert.Empty(results);
            Assert.Single(Directory.GetFiles(directory.FullName));
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
