using System.Globalization;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Consists;
using RailworksForge.Core.Consists.Commands;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Vehicles;
using RailworksForge.Core.Tests.Support;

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
        var document = TestResources.ParseXml("Scenario.bin.xml");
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
        var document = TestResources.ParseXml("Scenario.bin.xml");
        var previous = GetServiceVehicles(document)[0];

        var generated = await GenerateWagon(document, previous);
        var cargo = generated.Element.QuerySelectorAll("cCargoComponent InitialLevel e").ToList();

        Assert.Equal(["100", "2.5"], cargo.Select(element => element.TextContent));
        Assert.Equal(["0000000000005940", "0000000000000440"], cargo.Select(element => element.GetAttribute("d:alt_encoding")));
    }

    [Fact]
    public async Task GenerateVehicle_GivesEveryCopiedElementAnIdNotUsedInTheScenario()
    {
        var document = TestResources.ParseXml("Scenario.bin.xml");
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
        var document = TestResources.ParseXml("Scenario.bin.xml");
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
        var document = TestResources.ParseXml("Scenario.bin.xml");
        var previous = GetServiceVehicles(document)[0];
        var consist = ParseWagon();

        var generation = VehicleGeneration.For(document);

        var generated = await VehicleGenerator.GenerateVehicle(generation, previous, consist, false, "82718");

        Assert.Equal("82718", generated.Number);
    }

    [Fact]
    public async Task GenerateVehicle_TwiceFromOneGeneration_GivesEachVehicleItsOwnIdsAndNumber()
    {
        var document = TestResources.ParseXml("Scenario.bin.xml");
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

    [Fact]
    public async Task ReplaceConsist_WithAShorterConsist_KeepsTheNumbersOfTheVehiclesItReplaces()
    {
        var document = TestResources.ParseXml("Scenario.bin.xml");
        var context = CreateContext(document);
        var consist = GetConsist(document, ServiceConsistId);
        var previousNumbers = GetServiceVehicles(document).Select(vehicle => vehicle.SelectTextContent("UniqueNumber")).ToList();
        var request = new ReplaceConsistRequest
        {
            Target = new TargetConsist(consist),
            PreloadConsist = CreatePreload(3),
        };

        await new ReplaceConsist(request).Run(context);

        var vehicles = GetServiceVehicles(document);
        var numbers = vehicles.Select(vehicle => vehicle.SelectTextContent("UniqueNumber"));
        var names = vehicles.Select(vehicle => vehicle.SelectTextContent("Name")).Distinct();
        var orphaned = ServiceVehicleUpdates.FindOrphanedInstructionTargets(document, previousNumbers.Skip(3));

        Assert.Equal(previousNumbers.Take(3), numbers);
        Assert.Equal(["TTA Liquid Tank Green"], names);
        Assert.Equal(previousNumbers.Skip(3), orphaned);
    }

    [Fact]
    public async Task ReplaceConsist_LeavesEveryIdInTheScenarioUnique()
    {
        var document = TestResources.ParseXml("Scenario.bin.xml");
        var context = CreateContext(document);
        var consist = GetConsist(document, ServiceConsistId);
        var request = new ReplaceConsistRequest
        {
            Target = new TargetConsist(consist),
            PreloadConsist = CreatePreload(8),
        };

        await new ReplaceConsist(request).Run(context);

        var ids = document.DocumentElement
            .DescendantsAndSelf<IElement>()
            .Select(element => element.GetAttribute("d:id"))
            .OfType<string>()
            .ToList();

        var numbers = GetServiceVehicles(document).Select(vehicle => vehicle.SelectTextContent("UniqueNumber")).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Equal(8, numbers.Count);
        Assert.Equal(numbers.Count, numbers.Distinct().Count());
    }

    [Fact]
    public async Task ReplaceConsist_WritesEachVehiclesReskinAndDirection()
    {
        var document = TestResources.ParseXml("Scenario.bin.xml");
        var context = CreateContext(document);
        var consist = GetConsist(document, ServiceConsistId);
        var reskin = new Blueprint
        {
            BlueprintSetIdProvider = "Repaints",
            BlueprintSetIdProduct = "Livery",
            BlueprintId = @"RailVehicles\TTA\Blue.xml",
        };
        var preload = CreatePreload(2);
        var entries = preload.ConsistEntries.ConvertAll(entry => new ConsistEntry
        {
            Blueprint = entry.Blueprint,
            Flipped = true,
            Reskin = reskin,
            Document = XmlParser.ParseDocument(WagonBlueprintXml),
        });
        var request = new ReplaceConsistRequest
        {
            Target = new TargetConsist(consist),
            PreloadConsist = new PreloadConsist
            {
                LocomotiveName = preload.LocomotiveName,
                DisplayName = preload.DisplayName,
                Blueprint = preload.Blueprint,
                ConsistEntries = entries,
                IsReskin = false,
            },
        };

        await new ReplaceConsist(request).Run(context);

        var vehicles = GetServiceVehicles(document);
        var reskinIds = vehicles.Select(
            vehicle => vehicle.ChildElement("ReskinBlueprintID")!
                .SelectTextContent("iBlueprintLibrary-cAbsoluteBlueprintID > BlueprintID"));
        var reskinProviders = vehicles.Select(
            vehicle => vehicle.ChildElement("ReskinBlueprintID")!.SelectTextContent("Provider"));
        var flipped = vehicles.Select(vehicle => vehicle.SelectTextContent("Component Flipped"));

        Assert.Equal([reskin.BlueprintId, reskin.BlueprintId], reskinIds);
        Assert.Equal(["Repaints", "Repaints"], reskinProviders);
        Assert.Equal(["1", "1"], flipped);
    }

    [Theory]
    [InlineData("cEngine,cWagon,cWagon", 0)]
    [InlineData("cWagon,cWagon,cEngine", 2)]
    [InlineData("cWagon,cWagon,cWagon", 0)]
    [InlineData("cEngine,cWagon,cEngine", 0)]
    public void GetLeadVehicle_MatchesTheConsistLeadRule(string components, int expectedIndex)
    {
        var vehicleXml = components
            .Split(',')
            .Select((component, index) => $"<cOwnedEntity d:id=\"{index + 1}\"><Component><{component}/></Component></cOwnedEntity>");

        var document = XmlParser.ParseDocument($"""
            <RailVehicles xmlns:d="http://www.kuju.com/TnT/2003/Delta">{string.Concat(vehicleXml)}</RailVehicles>
            """);

        var railVehicles = document.DocumentElement;
        var lead = ConsistVehicleElements.GetLeadVehicle(railVehicles);

        Assert.Same(railVehicles.Children[expectedIndex], lead);
    }

    private static PreloadConsist CreatePreload(int length)
    {
        var entries = Enumerable
            .Range(0, length)
            .Select(_ => new ConsistEntry
            {
                Blueprint = WagonBlueprint,
                Flipped = false,
                Document = XmlParser.ParseDocument(WagonBlueprintXml),
            })
            .ToList();

        return new PreloadConsist
        {
            LocomotiveName = "TTA",
            DisplayName = "TTA",
            Blueprint = WagonBlueprint,
            ConsistEntries = entries,
            IsReskin = false,
        };
    }

    private static ConsistCommandContext CreateContext(IDocument document)
    {
        var route = new Route
        {
            Id = "route",
            Name = "Route",
            RoutePropertiesPath = "/routes/route/RouteProperties.xml",
            DirectoryPath = "/routes/route",
            PackagingType = PackagingType.Unpacked,
        };

        var scenario = new Scenario
        {
            Id = "scenario",
            Route = route,
            Name = "Scenario",
            Locomotive = "Locomotive",
            Duration = 60,
            Rating = 1,
            DirectoryPath = "/routes/route/Scenarios/scenario",
            ScenarioPropertiesPath = "/routes/route/Scenarios/scenario/ScenarioProperties.xml",
            AssetPath = AssetPath.Empty,
        };

        return new ConsistCommandContext
        {
            Scenario = scenario,
            ScenarioDocument = document,
            ScenarioPropertiesDocument = document,
        };
    }

    private static Consist GetConsist(IDocument document, string consistId)
    {
        var nodes = ScenarioNode.ReadConsists(document);

        return nodes
            .Select((node, index) => Consist.ParseScenarioConsist(node, index))
            .OfType<Consist>()
            .First(candidate => candidate.Id == consistId);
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
}
