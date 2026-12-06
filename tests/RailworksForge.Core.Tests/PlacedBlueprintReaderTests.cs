using RailworksForge.Core.Assets;
using RailworksForge.Core.Routes;
using RailworksForge.Xml;
using RailworksForge.Core.Tests.Support;

namespace RailworksForge.Core.Tests;

public class PlacedBlueprintReaderTests
{
    private const string PlacedBlueprintSelector =
        "cDynamicEntity iBlueprintLibrary-cAbsoluteBlueprintID, "
        + "Network-cSectionGenericProperties iBlueprintLibrary-cAbsoluteBlueprintID";

    [Theory]
    [InlineData("+000000+000000.bin")]
    [InlineData("ScenarioNetworkProperties.bin")]
    public void Read_FindsTheBlueprintsTheConvertedXmlPlaces(string name)
    {
        var expected = ReadFromConvertedXml(name);
        var blueprints = PlacedBlueprintReader.Read(TestResources.ReadBytes(name));

        Assert.NotEmpty(expected);
        Assert.Equal(expected, blueprints);
    }

    [Fact]
    public void Read_AcceptsTilesSavedAsXml()
    {
        var expected = ReadFromConvertedXml("+000000+000000.bin");
        var blueprints = PlacedBlueprintReader.Read(TestResources.ReadBytes("+000000+000000.bin.xml"));

        Assert.Equal(expected, blueprints);
    }

    [Fact]
    public void Read_IgnoresBlueprintsOutsideEntitiesAndNetworkSections()
    {
        var blueprints = PlacedBlueprintReader.Read(TestResources.ReadBytes("Scenario.bin"));

        Assert.Empty(blueprints);
    }

    private static HashSet<Blueprint> ReadFromConvertedXml(string name)
    {
        using var xml = new MemoryStream(TestResources.ReadBytes(name + ".xml"));
        var document = XmlDocuments.Parse(xml);

        return document
            .QuerySelectorAll(PlacedBlueprintSelector)
            .Select(element => new Blueprint
            {
                BlueprintSetIdProvider = element.SelectTextContent("Provider"),
                BlueprintSetIdProduct = element.SelectTextContent("Product"),
                BlueprintId = element.SelectTextContent("BlueprintID"),
            })
            .Where(blueprint => !string.IsNullOrWhiteSpace(blueprint.BlueprintId))
            .ToHashSet();
    }
}
