using System.IO.Compression;

using RailworksForge.Core.Common;
using RailworksForge.Core.Content;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Tests;

[Collection(nameof(GameDirectoryServiceTests))]
public sealed class ScenarioContentServiceTests : IDisposable
{
    private const string ScenarioId = "0595f9fc-5318-4bd3-9311-8ec33b2aa87b";

    private readonly DirectoryInfo _game = Directory.CreateTempSubdirectory("railworks-content-");
    private readonly ScenarioService _scenarios = new(new EmptyScenarioDatabase());
    private readonly ScenarioContentService _content = new(new ContentOriginService(() => SteamDlcCatalogue.Empty));
    private readonly Progress<ScenarioContentProgress> _progress = new();

    public ScenarioContentServiceTests()
    {
        Directory.CreateDirectory(Path.Join(_game.FullName, "Assets"));
        Directory.CreateDirectory(Path.Join(_game.FullName, "Content", "Routes", "route"));
        Paths.OverrideGameDirectory(_game.FullName);
        Cache.ClearAcquisitionStates();
        InstallBlueprint("Kuju", "RailSimulator", @"RailVehicles\Diesel\Class47\Class47.xml");
        InstallBlueprint("Kuju", "RailSimulator", @"RailVehicles\Freight\Coal.xml");
    }

    public void Dispose()
    {
        Paths.OverrideGameDirectory(string.Empty);
        Cache.ClearAcquisitionStates();
        _game.Delete(recursive: true);
    }

    [Fact]
    public void CheckRequiredContent_ReportsUninstalledRequiredProductsAndMissingLocomotives()
    {
        var properties = PropertiesXml(
            requiredProducts: [("Kuju", "RailSimulator"), ("JustTrains", "Class20")],
            locomotives:
            [
                ("Kuju", "RailSimulator", @"RailVehicles\Diesel\Class66\Class66.xml"),
                ("Kuju", "RailSimulator", @"RailVehicles\Diesel\Class66\Class66.xml"),
                ("Kuju", "RailSimulator", @"RailVehicles\Diesel\Class47\Class47.xml"),
            ]);

        WriteLooseFile("ScenarioProperties.xml", properties);

        var status = Assert.Single(_content.CheckRequiredContent(GetScenarios(), CancellationToken.None));

        Assert.Equal(ScenarioId, status.ScenarioId);
        Assert.Equal(ScenarioContentCheck.Required, status.Check);
        Assert.Equal(@"JustTrains\Class20", Assert.Single(status.MissingProducts).Product.ToString());
        Assert.Equal(@"RailVehicles\Diesel\Class66\Class66.xml", Assert.Single(status.MissingBlueprints).BlueprintId);
        Assert.True(status.HasMissingContent);
    }

    [Fact]
    public void CheckRequiredContent_MatchesProductFoldersWhateverTheirCase()
    {
        WriteLooseFile("ScenarioProperties.xml", PropertiesXml(requiredProducts: [("KUJU", "railsimulator")]));

        var status = Assert.Single(_content.CheckRequiredContent(GetScenarios(), CancellationToken.None));

        Assert.False(status.HasMissingContent);
    }

    [Fact]
    public async Task CheckAllContent_ReadsEveryVehicleAndReskinFromTheScenario()
    {
        WriteLooseFile("ScenarioProperties.xml", PropertiesXml());
        WriteLooseFile("Scenario.bin", ScenarioXml(
            ("Kuju", "RailSimulator", @"RailVehicles\Diesel\Class47\Class47.xml"),
            ("Kuju", "RailSimulator", @"RailVehicles\Freight\Coal.xml"),
            ("Kuju", "RailSimulator", @"RailVehicles\Freight\Ballast.xml"),
            ("Repaints", "Freightliner", @"RailVehicles\Class47\Green.xml")));

        var status = Assert.Single(await _content.CheckAllContent(GetScenarios(), _progress, CancellationToken.None));

        Assert.Equal(ScenarioContentCheck.Full, status.Check);
        Assert.Equal(@"Repaints\Freightliner", Assert.Single(status.MissingProducts).Product.ToString());
        Assert.Equal(@"RailVehicles\Freight\Ballast.xml", Assert.Single(status.MissingBlueprints).BlueprintId);
        Assert.Null(status.Error);
    }

    [Fact]
    public async Task CheckAllContent_ReadsObjectsTheScenarioPlacesInItsSceneryTiles()
    {
        WriteLooseFile("ScenarioProperties.xml", PropertiesXml());
        WriteLooseFile("Scenario.bin", ScenarioXml());
        WriteLooseFile(@"Scenery\+000000+000000.bin", SceneryXml("RSC", "IndustrialNorth", @"Scenery\Crane.xml"));

        var status = Assert.Single(await _content.CheckAllContent(GetScenarios(), _progress, CancellationToken.None));

        Assert.Equal(@"RSC\IndustrialNorth", Assert.Single(status.MissingProducts).Product.ToString());
    }

    [Fact]
    public async Task CheckAllContent_ReadsATemplatesInitialSave()
    {
        WriteLooseFile("ScenarioProperties.xml", PropertiesXml());
        WriteLooseFile("InitialSave.bin", ScenarioXml(("JustTrains", "Class20", @"RailVehicles\Class20.xml")));

        var status = Assert.Single(await _content.CheckAllContent(GetScenarios(), _progress, CancellationToken.None));

        Assert.Equal(@"JustTrains\Class20", Assert.Single(status.MissingProducts).Product.ToString());
    }

    [Fact]
    public async Task CheckAllContent_WithoutAScenarioFile_ChecksTheLocomotivesItsPropertiesList()
    {
        var properties = PropertiesXml(locomotives: [("JustTrains", "Class20", @"RailVehicles\Class20.xml")]);

        WriteLooseFile("ScenarioProperties.xml", properties);

        var status = Assert.Single(await _content.CheckAllContent(GetScenarios(), _progress, CancellationToken.None));

        Assert.Equal(@"JustTrains\Class20", Assert.Single(status.MissingProducts).Product.ToString());
        Assert.Null(status.Error);
    }

    [Fact]
    public async Task CheckAllContent_ReadsAPackedScenarioFromTheRouteArchive()
    {
        var properties = PropertiesXml();
        var scenarioXml = ScenarioXml(("JustTrains", "Class20", @"RailVehicles\Class20.xml"));

        WritePackedFiles(("ScenarioProperties.xml", properties), ("Scenario.bin", scenarioXml));

        var scenario = Assert.Single(GetScenarios());
        var status = Assert.Single(await _content.CheckAllContent([scenario], _progress, CancellationToken.None));

        Assert.Equal(PackagingType.Packed, scenario.PackagingType);
        Assert.Equal(@"JustTrains\Class20", Assert.Single(status.MissingProducts).Product.ToString());
    }

    [Fact]
    public async Task CheckAllContent_UnreadableScenario_IsReportedWithoutStoppingTheCheck()
    {
        WriteLooseFile("ScenarioProperties.xml", PropertiesXml());
        WriteLooseFile("Scenario.bin", "<not xml");
        var reported = new List<ScenarioContentProgress>();

        var scenarios = GetScenarios();
        var statuses = await _content.CheckAllContent(
            scenarios,
            new SynchronousProgress(reported.Add),
            CancellationToken.None);
        var status = Assert.Single(statuses);

        Assert.NotNull(status.Error);
        Assert.Same(status, Assert.Single(reported).Status);
    }

    private List<Scenario> GetScenarios()
    {
        var routeDirectory = Path.Join(_game.FullName, "Content", "Routes", "route");
        var route = new Route
        {
            Id = "route",
            Name = "Route",
            RoutePropertiesPath = Path.Join(routeDirectory, "RouteProperties.xml"),
            DirectoryPath = routeDirectory,
            PackagingType = PackagingType.Unpacked,
        };

        return _scenarios.GetScenarios(route);
    }

    private void InstallBlueprint(string provider, string product, string blueprintId)
    {
        var blueprintFile = Path.ChangeExtension(blueprintId.Replace('\\', '/'), ".bin");
        var path = Path.Join(_game.FullName, "Assets", provider, product, blueprintFile);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "blueprint");
    }

    private void WriteLooseFile(string relativePath, string content)
    {
        var scenarioFile = relativePath.Replace('\\', '/');
        var path = Path.Join(_game.FullName, "Content", "Routes", "route", "Scenarios", ScenarioId, scenarioFile);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private void WritePackedFiles(params (string Path, string Content)[] files)
    {
        var archivePath = Path.Join(_game.FullName, "Content", "Routes", "route", "MainContent.ap");
        using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create);

        foreach (var (path, content) in files)
        {
            using var writer = new StreamWriter(archive.CreateEntry($"Scenarios/{ScenarioId}/{path}").Open());

            writer.Write(content);
        }
    }

    private static string PropertiesXml(
        (string Provider, string Product)[]? requiredProducts = null,
        (string Provider, string Product, string BlueprintId)[]? locomotives = null)
    {
        var required = string.Concat((requiredProducts ?? []).Select(product => $"""
            <iBlueprintLibrary-cBlueprintSetID>
                <Provider d:type="cDeltaString">{product.Provider}</Provider>
                <Product d:type="cDeltaString">{product.Product}</Product>
            </iBlueprintLibrary-cBlueprintSetID>
            """));
        var services = string.Concat((locomotives ?? []).Select((locomotive, index) => $"""
            <sDriverFrontEndDetails d:id="{index + 1}">
                <LocoName><Localisation-cUserLocalisedString><English d:type="cDeltaString">Loco {index}</English></Localisation-cUserLocalisedString></LocoName>
                <ServiceName><Localisation-cUserLocalisedString><English d:type="cDeltaString">Service {index}</English><Key d:type="cDeltaString">key-{index}</Key></Localisation-cUserLocalisedString></ServiceName>
                <LocoBP>
                    <iBlueprintLibrary-cAbsoluteBlueprintID>
                        <BlueprintSetID>
                            <iBlueprintLibrary-cBlueprintSetID>
                                <Provider d:type="cDeltaString">{locomotive.Provider}</Provider>
                                <Product d:type="cDeltaString">{locomotive.Product}</Product>
                            </iBlueprintLibrary-cBlueprintSetID>
                        </BlueprintSetID>
                        <BlueprintID d:type="cDeltaString">{locomotive.BlueprintId}</BlueprintID>
                    </iBlueprintLibrary-cAbsoluteBlueprintID>
                </LocoBP>
            </sDriverFrontEndDetails>
            """));

        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cScenarioProperties xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0" d:id="1">
                <ID><cGUID><DevString d:type="cDeltaString">{ScenarioId}</DevString></cGUID></ID>
                <DisplayName><Localisation-cUserLocalisedString><English d:type="cDeltaString">Freight</English></Localisation-cUserLocalisedString></DisplayName>
                <FrontEndDriverList>{services}</FrontEndDriverList>
                <RequiredSet>{required}</RequiredSet>
            </cScenarioProperties>
            """;
    }

    private static string ScenarioXml(params (string Provider, string Product, string BlueprintId)[] vehicles)
    {
        var entities = string.Concat(vehicles.Select(vehicle => $"""
            <cOwnedEntity>
                <BlueprintID>{BlueprintIdXml(vehicle.Provider, vehicle.Product, vehicle.BlueprintId)}</BlueprintID>
                <ReskinBlueprintID>{BlueprintIdXml(string.Empty, string.Empty, string.Empty)}</ReskinBlueprintID>
            </cOwnedEntity>
            """));

        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cRecordSet xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0">
                <Record><cConsist><RailVehicles>{entities}</RailVehicles></cConsist></Record>
            </cRecordSet>
            """;
    }

    private static string SceneryXml(string provider, string product, string blueprintId)
    {
        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cRecordSet xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0">
                <Record><cDynamicEntity><BlueprintID>{BlueprintIdXml(provider, product, blueprintId)}</BlueprintID></cDynamicEntity></Record>
            </cRecordSet>
            """;
    }

    private static string BlueprintIdXml(string provider, string product, string blueprintId)
    {
        return $"""
            <iBlueprintLibrary-cAbsoluteBlueprintID>
                <BlueprintSetID>
                    <iBlueprintLibrary-cBlueprintSetID>
                        <Provider d:type="cDeltaString">{provider}</Provider>
                        <Product d:type="cDeltaString">{product}</Product>
                    </iBlueprintLibrary-cBlueprintSetID>
                </BlueprintSetID>
                <BlueprintID d:type="cDeltaString">{blueprintId}</BlueprintID>
            </iBlueprintLibrary-cAbsoluteBlueprintID>
            """;
    }

    private sealed class SynchronousProgress(
        Action<ScenarioContentProgress> report) : IProgress<ScenarioContentProgress>
    {
        public void Report(ScenarioContentProgress value)
        {
            report(value);
        }
    }
}
