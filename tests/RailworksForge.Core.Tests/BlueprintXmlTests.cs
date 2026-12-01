using RailworksForge.Core.Assets;

namespace RailworksForge.Core.Tests;

public class BlueprintXmlTests
{
    [Fact]
    public async Task GetXmlDocument_ReportsProductThatIsNotInstalled()
    {
        var blueprint = new Blueprint
        {
            BlueprintSetIdProvider = $"MissingProvider{Guid.NewGuid():N}",
            BlueprintSetIdProduct = "MissingProduct",
            BlueprintId = @"Scenery\Trees\Oak.xml",
        };

        var exception = await Assert.ThrowsAsync<Exception>(() => blueprint.GetXmlDocument());

        Assert.Contains("product is not installed", exception.Message);
    }
}
