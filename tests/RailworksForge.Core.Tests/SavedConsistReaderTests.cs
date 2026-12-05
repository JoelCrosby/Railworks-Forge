using AngleSharp.Dom;
using AngleSharp.Xml;

using RailworksForge.Core.Common;
using RailworksForge.Core.Consists;
using RailworksForge.Core.Extensions;

namespace RailworksForge.Core.Tests;

public class SavedConsistReaderTests
{
    [Fact]
    public async Task Read_KeepsEachVehiclesBlueprintAndDirectionInOrder()
    {
        var railVehicles = LoadScenarioTrains().First(
            vehicles => vehicles.QuerySelector("cOwnedEntity Component cEngine") is not null);
        var vehicles = railVehicles.Children.ToList();
        var preset = Preset(railVehicles.ToXml());

        var consist = await SavedConsistReader.Read(preset, CancellationToken.None);

        var expectedIds = vehicles
            .Select(vehicle => vehicle.SelectTextContent(
                "BlueprintID iBlueprintLibrary-cAbsoluteBlueprintID BlueprintID"))
            .ToList();
        var expectedFlipped = vehicles
            .Select(vehicle => vehicle.SelectTextContent("Component Flipped") is "1")
            .ToList();

        Assert.Equal(expectedIds, consist.ConsistEntries.Select(entry => entry.Blueprint.BlueprintId));
        Assert.Equal(expectedFlipped, consist.ConsistEntries.Select(entry => entry.Flipped));
        Assert.All(consist.ConsistEntries, entry => Assert.Null(entry.Reskin));
        Assert.Equal("Riviera Express", consist.DisplayName);
        Assert.Equal("Class 47", consist.LocomotiveName);
    }

    [Fact]
    public async Task Read_UsesAnEngineAtTheBackAsTheLead()
    {
        var preset = Preset(
            $"<RailVehicles>{Vehicle("cWagon", "wagon.xml")}{Vehicle("cEngine", "engine.xml")}</RailVehicles>");

        var consist = await SavedConsistReader.Read(preset, CancellationToken.None);

        Assert.Equal("engine.xml", consist.Blueprint.BlueprintId);
        Assert.Equal(["wagon.xml", "engine.xml"], consist.ConsistEntries.Select(entry => entry.Blueprint.BlueprintId));
    }

    [Fact]
    public async Task Read_WithTheOnlyEngineInTheMiddle_LeadsWithTheFirstVehicle()
    {
        var vehicles = $"{Vehicle("cWagon", "front.xml")}{Vehicle("cEngine", "engine.xml")}{Vehicle("cWagon", "back.xml")}";
        var preset = Preset($"<RailVehicles>{vehicles}</RailVehicles>");

        var consist = await SavedConsistReader.Read(preset, CancellationToken.None);

        Assert.Equal("front.xml", consist.Blueprint.BlueprintId);
    }

    [Fact]
    public async Task Read_KeepsAVehiclesReskin()
    {
        var reskin = BlueprintElement("ReskinBlueprintID", "Repaints", "Livery", "reskin.xml");
        var preset = Preset($"<RailVehicles>{Vehicle("cEngine", "engine.xml", reskin, flipped: true)}</RailVehicles>");

        var consist = await SavedConsistReader.Read(preset, CancellationToken.None);

        var entry = Assert.Single(consist.ConsistEntries);

        Assert.True(entry.Flipped);
        Assert.Equal("reskin.xml", entry.Reskin?.BlueprintId);
        Assert.Equal("Repaints", entry.Reskin?.BlueprintSetIdProvider);
        Assert.Equal("Livery", entry.Reskin?.BlueprintSetIdProduct);
    }

    [Fact]
    public async Task Read_RefusesAPresetWithoutVehicles()
    {
        var preset = Preset("<RailVehicles />");

        await Assert.ThrowsAsync<InvalidDataException>(() => SavedConsistReader.Read(preset, CancellationToken.None));
    }

    private static SavedConsist Preset(string consistElement)
    {
        return new SavedConsist
        {
            Name = "Riviera Express",
            LocomotiveName = "Class 47",
            ConsistElement = consistElement,
        };
    }

    private static List<IElement> LoadScenarioTrains()
    {
        using var resource = typeof(SavedConsistReaderTests).Assembly
            .GetManifestResourceStream("RailworksForge.Core.Tests.Resources.Scenario.bin.xml")!;
        var document = XmlParser.ParseDocument(resource);

        return document.QuerySelectorAll("cConsist > RailVehicles").ToList();
    }

    private static string Vehicle(string component, string blueprintId, string reskin = "", bool flipped = false)
    {
        var flippedValue = flipped ? "1" : "0";
        var blueprint = BlueprintElement("BlueprintID", "Kuju", "RailSimulator", blueprintId);

        return $"""
            <cOwnedEntity d:id="1">
                <Component><{component} d:id="2"><Flipped d:type="bool">{flippedValue}</Flipped></{component}></Component>
                {blueprint}
                {reskin}
            </cOwnedEntity>
            """;
    }

    private static string BlueprintElement(string name, string provider, string product, string blueprintId)
    {
        return $"""
            <{name}>
                <iBlueprintLibrary-cAbsoluteBlueprintID>
                    <BlueprintSetID>
                        <iBlueprintLibrary-cBlueprintSetID>
                            <Provider d:type="cDeltaString">{provider}</Provider>
                            <Product d:type="cDeltaString">{product}</Product>
                        </iBlueprintLibrary-cBlueprintSetID>
                    </BlueprintSetID>
                    <BlueprintID d:type="cDeltaString">{blueprintId}</BlueprintID>
                </iBlueprintLibrary-cAbsoluteBlueprintID>
            </{name}>
            """;
    }
}
