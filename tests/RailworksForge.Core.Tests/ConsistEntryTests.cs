using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Consists;

namespace RailworksForge.Core.Tests;

[Collection(nameof(GameDirectoryServiceTests))]
public sealed class ConsistEntryTests : IDisposable
{
    private readonly DirectoryInfo _game = Directory.CreateTempSubdirectory("railworks-consist-entry-");

    public ConsistEntryTests()
    {
        Paths.OverrideGameDirectory(_game.FullName);
    }

    public void Dispose()
    {
        Paths.OverrideGameDirectory(string.Empty);
        _game.Delete(recursive: true);
    }

    [Theory]
    [InlineData(@"RailVehicles\Diesel\Loco.xml", "RailVehicles/Diesel/Loco.bin.xml")]
    [InlineData(@"RailVehicles\Diesel\Loco.XML", "RailVehicles/Diesel/Loco.bin.xml")]
    [InlineData(@"RailVehicles\Diesel.xml\Loco.xml", "RailVehicles/Diesel.xml/Loco.bin.xml")]
    public async Task GetXmlDocument_ReadsTheConvertedBlueprintBesideItsBinary(string blueprintId, string convertedFile)
    {
        var entry = new ConsistEntry
        {
            Blueprint = new Blueprint
            {
                BlueprintSetIdProvider = "Provider",
                BlueprintSetIdProduct = "Product",
                BlueprintId = blueprintId,
            },
            Flipped = false,
        };
        var convertedPath = Path.Join(_game.FullName, "Assets", "Provider", "Product", convertedFile);

        Directory.CreateDirectory(Path.GetDirectoryName(convertedPath)!);
        await File.WriteAllTextAsync(convertedPath, "<cConsistBlueprint><Name>Loco</Name></cConsistBlueprint>");

        var document = await entry.GetXmlDocument();

        Assert.Equal("Loco", document.QuerySelector("Name")?.TextContent);
    }
}
