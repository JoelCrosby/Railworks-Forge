using NSubstitute;
using NSubstitute.ExceptionExtensions;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Consists;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Vehicles;

namespace RailworksForge.Core.Tests;

[Collection(nameof(GameDirectoryServiceTests))]
public sealed class RouteVehicleServiceTests : IDisposable
{
    private const string TankWagon = @"RailVehicles\Freight\TTALiquidTank\Green\Wagon\TTA_Green.xml";

    private readonly DirectoryInfo _game = Directory.CreateTempSubdirectory("railworks-vehicles-");
    private readonly IScenarioService _scenarios = Substitute.For<IScenarioService>();
    private readonly RouteVehicleService _service;

    public RouteVehicleServiceTests()
    {
        Directory.CreateDirectory(Path.Join(_game.FullName, "Assets"));
        Paths.OverrideGameDirectory(_game.FullName);
        _service = new RouteVehicleService(_scenarios);
    }

    public void Dispose()
    {
        Paths.OverrideGameDirectory(string.Empty);
        _game.Delete(recursive: true);
    }

    [Fact]
    public async Task GetVehicleUsage_CountsEachBlueprintAcrossTheScenariosThatUseIt()
    {
        var binary = GetResourceBytes("Scenario.bin");
        var first = WriteScenario("1A01 Morning", binary);
        var second = WriteScenario("1A02 Evening", binary);
        var template = WriteScenario("Quick Drive", binary: null);
        var expected = ScenarioNode
            .ReadConsists(binary, CancellationToken.None)
            .Select(Consist.ParseScenarioConsist)
            .OfType<Consist>()
            .SelectMany(consist => consist.Vehicles)
            .GroupBy(vehicle => vehicle.Blueprint.BlueprintId.ToLowerInvariant())
            .ToDictionary(group => group.Key, group => group.Count() * 2);

        var usage = await _service.GetVehicleUsage([first, second, template], CancellationToken.None);

        var tankWagon = Assert.Single(
            usage,
            vehicle => vehicle.Blueprint.BlueprintId.Equals(TankWagon, StringComparison.OrdinalIgnoreCase));

        var counts = usage.ToDictionary(
            vehicle => vehicle.Blueprint.BlueprintId.ToLowerInvariant(),
            vehicle => vehicle.VehicleCount);

        Assert.Equal(expected, counts);
        Assert.Equal("TTA Liquid Tank Green", tankWagon.Name);
        Assert.Equal(BlueprintType.Wagon, tankWagon.BlueprintType);
        Assert.Equal([first, second], tankWagon.Scenarios);
        Assert.False(tankWagon.IsInstalled);
    }

    [Fact]
    public async Task GetVehicleUsage_LeavesOutAScenarioThatCannotBeRead()
    {
        var readable = WriteScenario("1A01 Morning", GetResourceBytes("Scenario.bin"));
        var unreadable = WriteScenario("1A02 Evening", binary: null);
        Directory.CreateDirectory(Path.Join(unreadable.DirectoryPath, "Scenario.bin"));

        var usage = await _service.GetVehicleUsage([readable, unreadable], CancellationToken.None);

        Assert.NotEmpty(usage);
        Assert.All(usage, vehicle => Assert.Equal([readable], vehicle.Scenarios));
    }

    [Fact]
    public async Task ReplaceVehicle_ReplacesMatchingVehiclesInEveryConsistAndSaves()
    {
        var scenario = WriteScenario("1A01 Morning", binary: null);
        var (editor, session) = CreateEditor(scenario);
        var freight = CreateConsist("freight");
        var passenger = CreateConsist("passenger");
        var tank = CreateVehicle("1", "kuju", "railsimulator", TankWagon.ToLowerInvariant().Replace('\\', '/'));
        var hopper = CreateVehicle("2", "Kuju", "RailSimulator", @"RailVehicles\Freight\HAA\HAA.xml");
        session.GetConsists(default).ReturnsForAnyArgs([freight, passenger]);
        session.GetVehicles(freight, Arg.Any<CancellationToken>()).Returns([tank, hopper]);
        session.GetVehicles(passenger, Arg.Any<CancellationToken>()).Returns([hopper]);
        editor.Apply(default).ReturnsForAnyArgs(true);
        var reports = new List<RouteVehicleReplacementProgress>();

        var replacement = Replacement(scenario);

        var results = await _service.ReplaceVehicle(
            replacement,
            new SynchronousProgress(reports.Add),
            CancellationToken.None);

        var result = Assert.Single(results);

        Assert.Equal(1, result.VehiclesReplaced);
        Assert.Null(result.Error);
        Assert.Same(result, Assert.Single(reports).Result);
        await session.Received(1).ReplaceVehicles(
            freight,
            Arg.Is<IEnumerable<ConsistRailVehicle>>(targets => targets.Single() == tank),
            Arg.Any<RollingStockEntry>());
        await session.DidNotReceive().ReplaceVehicles(
            passenger,
            Arg.Any<IEnumerable<ConsistRailVehicle>>(),
            Arg.Any<RollingStockEntry>());
        await editor.Received(1).Apply(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReplaceVehicle_LeavesAScenarioWithoutTheVehicleUnsaved()
    {
        var scenario = WriteScenario("1A01 Morning", binary: null);
        var (editor, session) = CreateEditor(scenario);
        var freight = CreateConsist("freight");
        session.GetConsists(default).ReturnsForAnyArgs([freight]);
        var haa = CreateVehicle("2", "Kuju", "RailSimulator", @"RailVehicles\HAA.xml");

        session.GetVehicles(freight, Arg.Any<CancellationToken>()).Returns([haa]);

        var replacement = Replacement(scenario);
        var results = await _service.ReplaceVehicle(
            replacement,
            new SynchronousProgress(_ => { }),
            CancellationToken.None);
        var result = Assert.Single(results);

        Assert.Equal(0, result.VehiclesReplaced);
        await editor.DidNotReceiveWithAnyArgs().Apply(default);
    }

    [Fact]
    public async Task ReplaceVehicle_ReportsAFailedScenarioAndCarriesOn()
    {
        var broken = WriteScenario("1A01 Morning", binary: null);
        var changed = WriteScenario("1A02 Evening", binary: null);
        var working = WriteScenario("1A03 Night", binary: null);
        var (brokenEditor, _) = CreateEditor(broken);
        var (changedEditor, changedSession) = CreateEditor(changed);
        var (workingEditor, workingSession) = CreateEditor(working);
        var freight = CreateConsist("freight");
        brokenEditor.GetSession(default).ThrowsAsyncForAnyArgs(new InvalidDataException("bad scenario"));
        foreach (var session in new[] { changedSession, workingSession })
        {
            session.GetConsists(default).ReturnsForAnyArgs([freight]);
            var tank = CreateVehicle("1", "Kuju", "RailSimulator", TankWagon);

            session.GetVehicles(freight, Arg.Any<CancellationToken>()).Returns([tank]);
        }
        changedEditor.Apply(default).ReturnsForAnyArgs(false);
        workingEditor.Apply(default).ReturnsForAnyArgs(true);

        var replacement = Replacement(broken, changed, working);

        var results = await _service.ReplaceVehicle(
            replacement,
            new SynchronousProgress(_ => { }),
            CancellationToken.None);

        Assert.Equal("bad scenario", results[0].Error);
        Assert.NotNull(results[1].Error);
        Assert.Null(results[2].Error);
        Assert.Equal(1, results[2].VehiclesReplaced);
    }

    private RouteVehicleReplacement Replacement(params Scenario[] scenarios)
    {
        var target = new Blueprint
        {
            BlueprintSetIdProvider = "Kuju",
            BlueprintSetIdProduct = "RailSimulator",
            BlueprintId = TankWagon,
        };
        var replacement = new RollingStockEntry
        {
            Blueprint = new Blueprint
            {
                BlueprintSetIdProvider = "DTG",
                BlueprintSetIdProduct = "TankWagons",
                BlueprintId = @"RailVehicles\TEA\TEA.xml",
            },
            LocomotiveName = "TEA",
            DisplayName = "TEA Tank",
            BlueprintType = BlueprintType.Wagon,
        };

        return new RouteVehicleReplacement { Target = target, Replacement = replacement, Scenarios = scenarios };
    }

    private (IScenarioEditor Editor, IScenarioEditSession Session) CreateEditor(Scenario scenario)
    {
        var editor = Substitute.For<IScenarioEditor>();
        var session = Substitute.For<IScenarioEditSession>();

        editor.GetSession(default).ReturnsForAnyArgs(session);
        _scenarios.CreateEditor(scenario).Returns(editor);

        return (editor, session);
    }

    private static Consist CreateConsist(string serviceName)
    {
        return new Consist
        {
            Id = serviceName,
            LocomotiveName = serviceName,
            ServiceName = serviceName,
            ServiceId = serviceName,
            BlueprintId = $"{serviceName}.xml",
            BlueprintSetIdProvider = "Kuju",
            BlueprintSetIdProduct = "RailSimulator",
            Vehicles = [],
        };
    }

    private static ConsistRailVehicle CreateVehicle(string id, string provider, string product, string blueprintId)
    {
        return new ConsistRailVehicle
        {
            Id = id,
            LocomotiveName = id,
            EntityID = id,
            SearchIndex = id,
            BlueprintId = blueprintId,
            BlueprintSetIdProvider = provider,
            BlueprintSetIdProduct = product,
        };
    }

    private Scenario WriteScenario(string name, byte[]? binary)
    {
        var routeDirectory = Path.Join(_game.FullName, "Content", "Routes", "route");
        var id = Guid.NewGuid().ToString();
        var directory = Path.Join(routeDirectory, "Scenarios", id);
        var propertiesPath = Path.Join(directory, "ScenarioProperties.xml");

        Directory.CreateDirectory(directory);
        File.WriteAllText(propertiesPath, $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cScenarioProperties xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0" d:id="1">
                <ID><cGUID><DevString d:type="cDeltaString">{id}</DevString></cGUID></ID>
                <DisplayName><Localisation-cUserLocalisedString><English d:type="cDeltaString">{name}</English></Localisation-cUserLocalisedString></DisplayName>
            </cScenarioProperties>
            """);

        if (binary is not null)
        {
            File.WriteAllBytes(Path.Join(directory, "Scenario.bin"), binary);
        }

        var route = new Route
        {
            Id = "route",
            Name = "Route",
            RoutePropertiesPath = Path.Join(routeDirectory, "RouteProperties.xml"),
            DirectoryPath = routeDirectory,
            PackagingType = PackagingType.Unpacked,
        };

        return Scenario.New(route, new AssetPath { Path = propertiesPath })!;
    }

    private static byte[] GetResourceBytes(string name)
    {
        var assembly = typeof(RouteVehicleServiceTests).Assembly;

        using var stream = assembly.GetManifestResourceStream($"RailworksForge.Core.Tests.Resources.{name}")!;
        using var buffer = new MemoryStream();

        stream.CopyTo(buffer);

        return buffer.ToArray();
    }

    private sealed class SynchronousProgress(
        Action<RouteVehicleReplacementProgress> report) : IProgress<RouteVehicleReplacementProgress>
    {
        public void Report(RouteVehicleReplacementProgress value)
        {
            report(value);
        }
    }
}
