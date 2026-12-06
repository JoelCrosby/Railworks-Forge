using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Content;
using RailworksForge.Core.ContentReports;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Tests;

[Collection(nameof(GameDirectoryServiceTests))]
public sealed class ContentReportServiceTests : IDisposable
{
    private const string FreightId = "0595f9fc-5318-4bd3-9311-8ec33b2aa87b";
    private const string PassengerId = "7d1b2c3a-1111-4bd3-9311-8ec33b2aa87b";

    private readonly DirectoryInfo _game = Directory.CreateTempSubdirectory("railworks-report-");
    private readonly ScenarioService _scenarios = new(new EmptyScenarioDatabase());
    private readonly ContentReportService _reports;
    private readonly Route _route;

    public ContentReportServiceTests()
    {
        var routeDirectory = Path.Join(_game.FullName, "Content", "Routes", "route");

        Directory.CreateDirectory(Path.Join(_game.FullName, "Assets"));
        Directory.CreateDirectory(routeDirectory);
        Paths.OverrideGameDirectory(_game.FullName);
        Cache.ClearAcquisitionStates();

        _reports = new ContentReportService(new ContentOriginService(() => SteamDlcCatalogue.Empty), _scenarios);
        _route = new Route
        {
            Id = "route",
            Name = "Route",
            RoutePropertiesPath = Path.Join(routeDirectory, "RouteProperties.xml"),
            DirectoryPath = routeDirectory,
            PackagingType = PackagingType.Unpacked,
        };

        InstallBlueprint("Kuju", "RailSimulator", @"RailVehicles\Diesel\Class47\Class47.xml");
        InstallBlueprint("RSC", "Partly", @"Scenery\Found.xml");
    }

    public void Dispose()
    {
        Paths.OverrideGameDirectory(string.Empty);
        Cache.ClearAcquisitionStates();
        _game.Delete(recursive: true);
    }

    [Fact]
    public async Task BuildForRoute_GroupsBlueprintsByProductWithTheirStatus()
    {
        WriteRouteTile(
            ("RSC", "Partly", @"Scenery\Found.xml"),
            ("RSC", "Partly", @"Scenery\Gone.xml"),
            ("DTG", "Absent", @"Scenery\Station.xml"),
            ("Kuju", "RailSimulator", @"RailVehicles\Diesel\Class47\Class47.xml"));

        var report = await BuildRouteReport(includeScenarios: false);

        var summary = report.Products
            .Select(product => (product.Product.ToString(), product.Status, product.BlueprintCount))
            .ToList();
        (string, ProductStatus, int)[] expected =
        [
            (@"DTG\Absent", ProductStatus.NotInstalled, 1),
            (@"RSC\Partly", ProductStatus.PartlyInstalled, 2),
            (@"Kuju\RailSimulator", ProductStatus.Installed, 1),
        ];

        Assert.Equal(expected, summary);
        Assert.Equal(@"Scenery\Gone.xml", Assert.Single(report.Products[1].MissingBlueprints).BlueprintId);
        Assert.Equal(@"Scenery\Station.xml", Assert.Single(report.Products[0].MissingBlueprints).BlueprintId);
        Assert.Empty(report.Products[2].MissingBlueprints);
        Assert.Equal(4, report.BlueprintCount);
        Assert.Equal(1, report.RouteFilesRead);
        Assert.Equal(ContentReportSubject.Route, report.Subject);
    }

    [Fact]
    public async Task BuildForRoute_MarksBaseGameProducts()
    {
        WriteRouteTile(
            ("kuju", "railsimulator", @"RailVehicles\Diesel\Class47\Class47.xml"),
            ("RSC", "Partly", @"Scenery\Found.xml"));

        var report = await BuildRouteReport(includeScenarios: false);

        var baseGame = report.Products.Single(product => product.IsBaseGame);

        Assert.Equal("railsimulator", baseGame.Product.Product);
        Assert.Equal(ProductStatus.Installed, baseGame.Status);
        Assert.Equal(2, report.Products.Count);
    }

    [Fact]
    public async Task BuildForRoute_CombinesProductsWhateverTheirCase()
    {
        WriteRouteTile(("RSC", "Partly", @"Scenery\Found.xml"), ("rsc", "PARTLY", @"scenery\found.xml"));
        WriteScenario(FreightId, "Freight", ("Rsc", "partly", @"Scenery\Gone.xml"));

        var report = await BuildRouteReport();

        var product = Assert.Single(report.Products);

        Assert.Equal(2, product.BlueprintCount);
        Assert.Equal(ProductStatus.PartlyInstalled, product.Status);
        Assert.Equal(@"Scenery\Gone.xml", Assert.Single(product.MissingBlueprints).BlueprintId);
    }

    [Fact]
    public async Task BuildForRoute_NamesTheRouteSceneryAndScenariosThatUseEachProduct()
    {
        WriteRouteTile(("RSC", "Partly", @"Scenery\Found.xml"));
        WriteScenario(FreightId, "Freight", ("RSC", "Partly", @"Scenery\Found.xml"), ("JT", "Class20", @"Class20.xml"));
        WriteScenario(PassengerId, "Passenger", ("JT", "Class20", @"Class20.xml"));

        var report = await BuildRouteReport();

        var partly = report.Products.Single(product => product.Product.Product == "Partly");
        var class20 = report.Products.Single(product => product.Product.Product == "Class20");
        var partlyUsers = partly.UsedBy.Select(user => (user.Kind, user.Name));
        var class20Users = class20.UsedBy.Select(user => user.Name).Order();

        Assert.Equal([(ContentUserKind.RouteScenery, "Route"), (ContentUserKind.Scenario, "Freight")], partlyUsers);
        Assert.Equal(["Freight", "Passenger"], class20Users);
        Assert.Equal(2, report.ScenariosRead);
        Assert.Equal(ProductStatus.Installed, partly.Status);
    }

    [Fact]
    public async Task WithUsers_NarrowsProductsAndCountsWithoutReadingAgain()
    {
        WriteRouteTile(("RSC", "Partly", @"Scenery\Found.xml"), ("RSC", "Partly", @"Scenery\Gone.xml"));
        WriteScenario(FreightId, "Freight", ("RSC", "Partly", @"Scenery\Found.xml"), ("JT", "Class20", @"Class20.xml"));

        var report = await BuildRouteReport();

        var scenariosOnly = report.WithUsers(includeRouteScenery: false, includeScenarios: true);
        var routeOnly = report.WithUsers(includeRouteScenery: true, includeScenarios: false);
        var scenarioPartly = scenariosOnly.Products.Single(product => product.Product.Product == "Partly");
        var routePartly = Assert.Single(routeOnly.Products);

        Assert.Equal(2, scenariosOnly.Products.Count);
        Assert.Equal(ProductStatus.Installed, scenarioPartly.Status);
        Assert.Equal(1, scenarioPartly.BlueprintCount);
        Assert.Equal(ContentUserKind.Scenario, Assert.Single(scenarioPartly.UsedBy).Kind);
        Assert.Equal(2, scenariosOnly.BlueprintCount);
        Assert.Equal(ProductStatus.PartlyInstalled, routePartly.Status);
        Assert.Equal(2, routePartly.BlueprintCount);
        Assert.Empty(report.WithUsers(includeRouteScenery: false, includeScenarios: false).Products);
    }

    [Fact]
    public async Task BuildForScenario_ReadsTheRouteSceneryOnlyWhenAsked()
    {
        WriteRouteTile(("DTG", "Absent", @"Scenery\Station.xml"));
        WriteScenario(FreightId, "Freight", ("JT", "Class20", @"Class20.xml"));

        var scenario = GetScenario(FreightId);
        var progress = new SynchronousProgress(_ => { });

        var withoutRoute = await _reports.BuildForScenario(
            scenario,
            includeRouteScenery: false,
            progress,
            CancellationToken.None);
        var withRoute = await _reports.BuildForScenario(
            scenario,
            includeRouteScenery: true,
            progress,
            CancellationToken.None);

        Assert.Equal(@"JT\Class20", Assert.Single(withoutRoute.Products).Product.ToString());
        Assert.Equal(0, withoutRoute.RouteFilesRead);
        Assert.Equal(ContentReportSubject.Scenario, withoutRoute.Subject);
        Assert.Equal("Freight", withoutRoute.ScenarioName);
        Assert.Equal("Route", withoutRoute.RouteName);
        Assert.Equal(2, withRoute.Products.Count);
        Assert.Equal(1, withRoute.RouteFilesRead);

        var absent = withRoute.Products.Single(product => product.Product.Product == "Absent");

        Assert.Equal(ContentUserKind.RouteScenery, Assert.Single(absent.UsedBy).Kind);
    }

    [Fact]
    public async Task BuildForRoute_RecordsAnUnreadableScenarioWithoutFailingTheReport()
    {
        WriteScenario(FreightId, "Freight", ("JT", "Class20", @"Class20.xml"));
        WriteScenarioFile(PassengerId, "ScenarioProperties.xml", PropertiesXml(PassengerId, "Passenger"));
        WriteScenarioFile(PassengerId, "Scenario.bin", "<not xml");

        var report = await BuildRouteReport();

        var error = Assert.Single(report.Errors);

        Assert.Equal(PassengerId, error.ScenarioId);
        Assert.Equal("Passenger", error.ScenarioName);
        Assert.Equal(@"JT\Class20", Assert.Single(report.Products).Product.ToString());
        Assert.Equal(1, report.ScenariosRead);
    }

    [Fact]
    public async Task BuildForRoute_RecordsAnUnreadableRouteFileWithoutFailingTheReport()
    {
        WriteRouteTile(("DTG", "Absent", @"Scenery\Station.xml"));
        var damagedPath = Path.Join(_route.DirectoryPath, "Scenery", "+000001+000000.bin");
        await File.WriteAllTextAsync(damagedPath, "<not xml", CancellationToken.None);

        var report = await BuildRouteReport(includeScenarios: false);

        var unreadable = Assert.Single(report.UnreadableRouteFiles);

        Assert.Equal(2, report.RouteFilesRead);
        Assert.Equal(@"DTG\Absent", Assert.Single(report.Products).Product.ToString());
        Assert.EndsWith("+000001+000000.bin", unreadable.Path);
        Assert.DoesNotContain(_game.FullName, unreadable.Path);
        Assert.DoesNotContain(_game.FullName, unreadable.Message);
    }

    [Theory]
    [InlineData("RailSimulator")]
    [InlineData("RailSimulatorCore")]
    [InlineData("railsimulatorus")]
    public void BaseGameProducts_IncludeEveryKujuCoreSet(string product)
    {
        Assert.True(BaseGameProducts.Contains(new ProductId { Provider = "Kuju", Product = product }));
    }

    [Fact]
    public async Task BuildForRoute_ReadsASerzSceneryTile()
    {
        var tilePath = Path.Join(_route.DirectoryPath, "Scenery", "+000000+000000.bin");
        var tile = GetResourceBytes("+000000+000000.bin");

        Directory.CreateDirectory(Path.GetDirectoryName(tilePath)!);
        await File.WriteAllBytesAsync(tilePath, tile, CancellationToken.None);

        var report = await BuildRouteReport(includeScenarios: false);

        var product = Assert.Single(report.Products);

        Assert.Equal(@"TotalizeMedia\GARL", product.Product.ToString());
        Assert.Equal(ProductStatus.NotInstalled, product.Status);
        Assert.Equal(product.BlueprintCount, product.MissingBlueprints.Count);
    }

    [Fact]
    public async Task BuildForRoute_ListsAProductAScenarioRequiresButNeverPlaces()
    {
        WriteScenario(FreightId, "Freight", ("JT", "Class20", @"Class20.xml"));
        WriteScenarioFile(
            FreightId,
            "ScenarioProperties.xml",
            PropertiesXml(FreightId, "Freight", ("DTG", "Declared"), ("Kuju", "RailSimulator")));

        var report = await BuildRouteReport();

        var declared = report.Products.Single(product => product.Product.Product == "Declared");
        var installed = report.Products.Single(product => product.Product.Product == "RailSimulator");
        var scenariosOnly = report.WithUsers(includeRouteScenery: false, includeScenarios: true);
        var routeOnly = report.WithUsers(includeRouteScenery: true, includeScenarios: false);

        Assert.Equal(ProductStatus.NotInstalled, declared.Status);
        Assert.Equal(0, declared.BlueprintCount);
        Assert.Equal("Freight", Assert.Single(declared.UsedBy).Name);
        Assert.Equal(ProductStatus.Installed, installed.Status);
        Assert.Equal(0, installed.BlueprintCount);
        Assert.Equal(3, scenariosOnly.Products.Count);
        Assert.Empty(routeOnly.Products);
    }

    [Fact]
    public async Task BuildForRoute_TreatsAProductWithoutANameAsNotInstalled()
    {
        InstallBlueprint("RSC", "Unnamed", @"Scenery\Found.xml");
        WriteRouteTile(("RSC", "", @"Scenery\Found.xml"));

        var report = await BuildRouteReport(includeScenarios: false);

        var product = Assert.Single(report.Products);

        Assert.Equal(ProductStatus.NotInstalled, product.Status);
        Assert.Equal(@"Scenery\Found.xml", Assert.Single(product.MissingBlueprints).BlueprintId);
    }

    [Fact]
    public async Task BuildForRoute_StopsWhenCancelled()
    {
        WriteRouteTile(("RSC", "Partly", @"Scenery\Found.xml"));
        WriteScenario(FreightId, "Freight", ("JT", "Class20", @"Class20.xml"));

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken.None);
        var stages = new List<ContentReportStage>();
        var progress = new SynchronousProgress(update =>
        {
            stages.Add(update.Stage);
            cancellation.Cancel();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _reports.BuildForRoute(_route, true, true, progress, cancellation.Token));

        Assert.DoesNotContain(ContentReportStage.MatchingSources, stages);
    }

    [Fact]
    public async Task BuildForRoute_ReportsEachStage()
    {
        WriteRouteTile(("RSC", "Partly", @"Scenery\Found.xml"));
        WriteScenario(FreightId, "Freight", ("JT", "Class20", @"Class20.xml"));

        var updates = new List<ContentReportProgress>();

        await _reports.BuildForRoute(
            _route,
            true,
            true,
            new SynchronousProgress(updates.Add),
            CancellationToken.None);

        var stages = updates.Select(update => update.Stage).Distinct();
        var scenarioUpdate = updates.Last(update => update.Stage is ContentReportStage.ReadingScenarios);

        ContentReportStage[] expected =
        [
            ContentReportStage.ReadingRouteFiles,
            ContentReportStage.ReadingScenarios,
            ContentReportStage.MatchingSources,
        ];

        Assert.Equal(expected, stages);
        Assert.Equal("Freight", scenarioUpdate.CurrentName);
        Assert.Equal(1, scenarioUpdate.Completed);
    }

    private Task<ContentReport> BuildRouteReport(bool includeScenarios = true)
    {
        return _reports.BuildForRoute(
            _route,
            true,
            includeScenarios,
            new SynchronousProgress(_ => { }),
            CancellationToken.None);
    }

    private Scenario GetScenario(string scenarioId)
    {
        return _scenarios
            .GetScenarios(_route, CancellationToken.None)
            .Single(scenario => scenario.Id == scenarioId);
    }

    private void InstallBlueprint(string provider, string product, string blueprintId)
    {
        var blueprintFile = Path.ChangeExtension(blueprintId.Replace('\\', '/'), ".bin");
        var path = Path.Join(_game.FullName, "Assets", provider, product, blueprintFile);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "blueprint");
    }

    private void WriteRouteTile(params (string Provider, string Product, string BlueprintId)[] blueprints)
    {
        var path = Path.Join(_route.DirectoryPath, "Scenery", "+000000+000000.bin");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, DynamicEntitiesXml(blueprints));
    }

    private void WriteScenario(
        string scenarioId,
        string name,
        params (string Provider, string Product, string BlueprintId)[] blueprints)
    {
        WriteScenarioFile(scenarioId, "ScenarioProperties.xml", PropertiesXml(scenarioId, name));
        WriteScenarioFile(scenarioId, @"Scenery\+000000+000000.bin", DynamicEntitiesXml(blueprints));
        WriteScenarioFile(scenarioId, "Scenario.bin", DynamicEntitiesXml([]));
    }

    private void WriteScenarioFile(string scenarioId, string relativePath, string content)
    {
        var scenarioFile = relativePath.Replace('\\', '/');
        var path = Path.Join(_route.DirectoryPath, "Scenarios", scenarioId, scenarioFile);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private static string PropertiesXml(
        string scenarioId,
        string name,
        params (string Provider, string Product)[] requiredProducts)
    {
        var requiredSets = string.Concat(requiredProducts.Select(product => $"""
            <iBlueprintLibrary-cBlueprintSetID>
                <Provider d:type="cDeltaString">{product.Provider}</Provider>
                <Product d:type="cDeltaString">{product.Product}</Product>
            </iBlueprintLibrary-cBlueprintSetID>
            """));

        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cScenarioProperties xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0" d:id="1">
                <ID><cGUID><DevString d:type="cDeltaString">{scenarioId}</DevString></cGUID></ID>
                <DisplayName><Localisation-cUserLocalisedString><English d:type="cDeltaString">{name}</English></Localisation-cUserLocalisedString></DisplayName>
                <FrontEndDriverList></FrontEndDriverList>
                <RequiredSet>{requiredSets}</RequiredSet>
            </cScenarioProperties>
            """;
    }

    private static string DynamicEntitiesXml(
        params (string Provider, string Product, string BlueprintId)[] blueprints)
    {
        var records = string.Concat(blueprints.Select(blueprint => $"""
            <cDynamicEntity>
                <BlueprintID>
                    <iBlueprintLibrary-cAbsoluteBlueprintID>
                        <BlueprintSetID>
                            <iBlueprintLibrary-cBlueprintSetID>
                                <Provider d:type="cDeltaString">{blueprint.Provider}</Provider>
                                <Product d:type="cDeltaString">{blueprint.Product}</Product>
                            </iBlueprintLibrary-cBlueprintSetID>
                        </BlueprintSetID>
                        <BlueprintID d:type="cDeltaString">{blueprint.BlueprintId}</BlueprintID>
                    </iBlueprintLibrary-cAbsoluteBlueprintID>
                </BlueprintID>
            </cDynamicEntity>
            """));

        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cRecordSet xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0">
                <Record>{records}</Record>
            </cRecordSet>
            """;
    }

    private static byte[] GetResourceBytes(string name)
    {
        var assembly = typeof(ContentReportServiceTests).Assembly;
        using var resource = assembly.GetManifestResourceStream($"RailworksForge.Core.Tests.Resources.{name}");
        using var output = new MemoryStream();

        resource!.CopyTo(output);

        return output.ToArray();
    }

    private sealed class SynchronousProgress(Action<ContentReportProgress> report) : IProgress<ContentReportProgress>
    {
        public void Report(ContentReportProgress value)
        {
            report(value);
        }
    }
}
