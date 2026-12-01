using System.Globalization;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Consists;
using RailworksForge.Core.Consists.Commands;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Vehicles;

namespace RailworksForge.Core.Tests;

public class VehicleGeneratorTests
{
    private const string ServiceConsistId = "547440632";

    private const string WagonBlueprintXml = """
        <cBlueprintLoader xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0">
            <Blueprint>
                <cWagonBlueprint d:id="1">
                    <Name d:type="cDeltaString">TTA Liquid Tank Green</Name>
                    <Mass d:type="sFloat32" d:alt_encoding="0000006066662D40" d:precision="string">14.7</Mass>
                    <CargoDef>
                        <cBulkCargoDef>
                            <Capacity d:type="sFloat32" d:alt_encoding="0000000000005940" d:precision="string">100</Capacity>
                        </cBulkCargoDef>
                        <cBulkCargoDef>
                            <Capacity d:type="sFloat32" d:precision="string">2.5</Capacity>
                        </cBulkCargoDef>
                    </CargoDef>
                </cWagonBlueprint>
            </Blueprint>
        </cBlueprintLoader>
        """;

    private static readonly Blueprint WagonBlueprint = new()
    {
        BlueprintSetIdProvider = "Kuju",
        BlueprintSetIdProduct = "RailSimulator",
        BlueprintId = @"RailVehicles\Freight\TTA\TTA.xml",
    };

    [Theory]
    [InlineData("en-GB")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void ParseConsist_ReadsWagonValuesWhateverTheLocale(string culture)
    {
        var consist = WithCulture(culture, ParseWagon);

        Assert.Equal("TTA Liquid Tank Green", consist.Name);
        Assert.Equal(14.7f, consist.Mass);
        Assert.Equal(new CargoComponent("100", "0000000000005940"), consist.CargoComponents[0]);
        Assert.Equal(new CargoComponent("2.5", "0000000000000440"), consist.CargoComponents[1]);
    }

    [Theory]
    [InlineData("en-GB")]
    [InlineData("fr-FR")]
    public async Task GenerateVehicle_WritesTheMassWithItsEncodingWhateverTheLocale(string culture)
    {
        var document = ParseScenario();
        var previous = GetServiceVehicles(document)[0];

        var generated = await WithCultureAsync(culture, () => GenerateWagon(document, previous));
        var totalMass = generated.Element.QuerySelector("TotalMass")!;

        Assert.Equal("14.7", totalMass.TextContent);
        Assert.Equal("0000006066662D40", totalMass.GetAttribute("d:alt_encoding"));
        Assert.Equal("TTA Liquid Tank Green", generated.Element.SelectTextContent("Name"));
    }

    [Fact]
    public async Task GenerateVehicle_WritesCargoWithItsEncoding()
    {
        var document = ParseScenario();
        var previous = GetServiceVehicles(document)[0];

        var generated = await GenerateWagon(document, previous);
        var cargo = generated.Element.QuerySelectorAll("cCargoComponent InitialLevel e").ToList();

        Assert.Equal(["100", "2.5"], cargo.Select(element => element.TextContent));
        Assert.Equal(["0000000000005940", "0000000000000440"], cargo.Select(element => element.GetAttribute("d:alt_encoding")));
    }

    [Fact]
    public async Task GenerateVehicle_GivesEveryCopiedElementAnIdNotUsedInTheScenario()
    {
        var document = ParseScenario();
        var vehicles = GetServiceVehicles(document);
        var previous = vehicles[0];

        var generated = await GenerateWagon(document, previous);

        previous.ParentElement!.AppendChild(generated.Element);

        var ids = document.DocumentElement
            .DescendantsAndSelf<IElement>()
            .Select(element => element.GetAttribute("d:id"))
            .OfType<string>()
            .ToList();

        var duplicateIds = ids.GroupBy(id => id).Where(group => group.Count() > 1).Select(group => group.Key);

        Assert.Empty(duplicateIds);
        Assert.DoesNotContain(string.Empty, ids);
    }

    [Fact]
    public async Task GenerateVehicle_WithoutANumberingList_UsesANumberNoOtherVehicleHas()
    {
        var document = ParseScenario();
        var previous = GetServiceVehicles(document)[0];
        var usedNumbers = document
            .QuerySelectorAll("RailVehicles cOwnedEntity UniqueNumber")
            .Select(element => element.TextContent)
            .ToList();

        var generated = await GenerateWagon(document, previous);

        Assert.False(string.IsNullOrWhiteSpace(generated.Number));
        Assert.DoesNotContain(generated.Number, usedNumbers);
        Assert.Equal(generated.Number, generated.Element.SelectTextContent("UniqueNumber"));
    }

    [Fact]
    public async Task GenerateVehicle_WithoutANumberingList_KeepsTheFallbackNumber()
    {
        var document = ParseScenario();
        var previous = GetServiceVehicles(document)[0];
        var consist = ParseWagon();

        var generation = VehicleGeneration.For(document);

        var generated = await VehicleGenerator.GenerateVehicle(generation, previous, consist, false, "82718");

        Assert.Equal("82718", generated.Number);
    }

    [Fact]
    public async Task GenerateVehicle_TwiceFromOneGeneration_GivesEachVehicleItsOwnIdsAndNumber()
    {
        var document = ParseScenario();
        var previous = GetServiceVehicles(document)[0];
        var generation = VehicleGeneration.For(document);

        var first = await VehicleGenerator.GenerateVehicle(generation, previous, ParseWagon(), false);
        var second = await VehicleGenerator.GenerateVehicle(generation, previous, ParseWagon(), false);

        previous.ParentElement!.AppendChild(first.Element);
        previous.ParentElement!.AppendChild(second.Element);

        var ids = document.DocumentElement
            .DescendantsAndSelf<IElement>()
            .Select(element => element.GetAttribute("d:id"))
            .OfType<string>()
            .ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.NotEqual(first.Number, second.Number);
    }

    [Fact]
    public void ParseConsist_ReadsANameNestedBelowTheBlueprint()
    {
        var nestedNameXml = WagonBlueprintXml.Replace(
            "<Name d:type=\"cDeltaString\">TTA Liquid Tank Green</Name>",
            "<Details><Name d:type=\"cDeltaString\">TTA Liquid Tank Green</Name></Details>");

        var blueprintDocument = XmlParser.ParseDocument(nestedNameXml);
        var consist = ScenarioConsist.ParseConsist(blueprintDocument, WagonBlueprint);

        Assert.Equal("TTA Liquid Tank Green", consist.Name);
    }

    [Fact]
    public void UpdateBlueprintSetCollection_UsesAnIdNoOtherElementHas()
    {
        var document = XmlParser.ParseDocument("""
            <cScenarioProperties xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0" d:id="100000005">
                <RBlueprintSetPreLoad>
                    <iBlueprintLibrary-cBlueprintSetID d:id="100000001">
                        <Provider d:type="cDeltaString">DTG</Provider>
                        <Product d:type="cDeltaString">Academy</Product>
                    </iBlueprintLibrary-cBlueprintSetID>
                </RBlueprintSetPreLoad>
                <RequiredSet>
                    <iBlueprintLibrary-cBlueprintSetID d:id="100000003">
                        <Provider d:type="cDeltaString">DTG</Provider>
                        <Product d:type="cDeltaString">Academy</Product>
                    </iBlueprintLibrary-cBlueprintSetID>
                </RequiredSet>
            </cScenarioProperties>
            """);

        ServiceVehicleUpdates.AddRequiredBlueprintSet(document, WagonBlueprint);

        var ids = document.DocumentElement
            .DescendantsAndSelf<IElement>()
            .Select(element => element.GetAttribute("d:id"))
            .OfType<string>()
            .ToList();

        Assert.Equal(5, ids.Count);
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void RenameInstructionTargets_SwapsNumbersWithoutRenamingTwice()
    {
        var document = XmlParser.ParseDocument("""
            <cRecordSet xmlns:d="http://www.kuju.com/TnT/2003/Delta">
                <cDriverInstructionTarget>
                    <RailVehicleNumber><e d:type="cDeltaString">A</e><e d:type="cDeltaString">B</e></RailVehicleNumber>
                </cDriverInstructionTarget>
            </cRecordSet>
            """);

        var numberChanges = new Dictionary<string, string> { ["A"] = "B", ["B"] = "A" };

        ServiceVehicleUpdates.RenameInstructionTargets(document, numberChanges);

        var targets = document.QuerySelectorAll("RailVehicleNumber e").Select(element => element.TextContent);

        Assert.Equal(["B", "A"], targets);
    }

    private static ScenarioConsist ParseWagon()
    {
        var blueprintDocument = XmlParser.ParseDocument(WagonBlueprintXml);

        return ScenarioConsist.ParseConsist(blueprintDocument, WagonBlueprint);
    }

    private static Task<GeneratedVehicle> GenerateWagon(IDocument document, IElement previous)
    {
        var consist = ParseWagon();
        var generation = VehicleGeneration.For(document);

        return VehicleGenerator.GenerateVehicle(generation, previous, consist, false);
    }

    private static List<IElement> GetServiceVehicles(IDocument document)
    {
        var serviceConsist = document.QuerySelectorAll("cConsist").First(element => element.GetAttribute("d:id") == ServiceConsistId);

        return serviceConsist.QuerySelectorAll("RailVehicles cOwnedEntity").ToList();
    }

    private static T WithCulture<T>(string culture, Func<T> action)
    {
        var previousCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

            return action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    private static async Task<T> WithCultureAsync<T>(string culture, Func<Task<T>> action)
    {
        var previousCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

            return await action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    private static IDocument ParseScenario()
    {
        using var resource = typeof(VehicleGeneratorTests).Assembly
            .GetManifestResourceStream("RailworksForge.Core.Tests.Resources.Scenario.bin.xml")!;

        return XmlParser.ParseDocument(resource);
    }
}
