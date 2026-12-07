using AngleSharp.Dom;

using RailworksForge.Core.Consists;
using RailworksForge.Core.Consists.Commands;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Tests.Support;

namespace RailworksForge.Core.Tests;

// The fixture's Petroleum Yard service collects wagons from a static consist by number, the first being 82704.
public class OrphanedTargetsTests
{
    private const string TargetedNumber = "82704";

    private readonly IDocument _document = TestResources.ParseXml("Scenario.bin.xml");
    private readonly Consist _wagons;
    private readonly List<ConsistRailVehicle> _wagonVehicles;
    private readonly int _targetedIndex;

    public OrphanedTargetsTests()
    {
        var nodes = ScenarioNode.ReadConsists(_document);
        var consists = nodes.Select((node, index) => Consist.ParseScenarioConsist(node, index)).OfType<Consist>();

        _wagons = consists.Single(consist => VehiclesOf(nodes, consist).Any(IsTargeted));
        _wagonVehicles = VehiclesOf(nodes, _wagons);
        _targetedIndex = _wagonVehicles.FindIndex(IsTargeted);
    }

    [Fact]
    public void ForDeletedVehicles_ReportsTheTargetedWagon()
    {
        var orphaned = OrphanedTargets.ForDeletedVehicles(_document, _wagons, [_wagonVehicles[_targetedIndex]]);

        Assert.Equal([TargetedNumber], orphaned);
    }

    [Fact]
    public void ForDeletedVehicles_AnUntargetedVehicle_ReportsNothing()
    {
        var targetedNumbers = TargetedNumbers();
        var nodes = ScenarioNode.ReadConsists(_document);
        var (consist, vehicle) = nodes
            .Select((node, index) => Consist.ParseScenarioConsist(node, index))
            .OfType<Consist>()
            .SelectMany(candidate => VehiclesOf(nodes, candidate).Select(vehicle => (candidate, vehicle)))
            .First(pair => !targetedNumbers.Contains(pair.vehicle.UniqueNumber ?? string.Empty));

        Assert.Empty(OrphanedTargets.ForDeletedVehicles(_document, consist, [vehicle]));
    }

    [Fact]
    public void ForDeletedConsists_ReportsEveryTargetedWagonItCarries()
    {
        var targetedNumbers = TargetedNumbers();
        var expected = _wagonVehicles
            .Select(vehicle => vehicle.UniqueNumber ?? string.Empty)
            .Where(targetedNumbers.Contains)
            .Distinct()
            .Order(StringComparer.Ordinal);

        var orphaned = OrphanedTargets.ForDeletedConsists(_document, [_wagons]);

        Assert.Contains(TargetedNumber, orphaned);
        Assert.Equal(expected, orphaned.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ForReplacedConsists_ReportsOnlyTheWagonsPastTheReplacementsLength()
    {
        var keepingTheWagon = OrphanedTargets.ForReplacedConsists(_document, [_wagons], _targetedIndex + 1);
        var droppingTheWagon = OrphanedTargets.ForReplacedConsists(_document, [_wagons], _targetedIndex);
        var keepingEveryWagon = OrphanedTargets.ForReplacedConsists(_document, [_wagons], _wagonVehicles.Count);

        Assert.DoesNotContain(TargetedNumber, keepingTheWagon);
        Assert.Contains(TargetedNumber, droppingTheWagon);
        Assert.Empty(keepingEveryWagon);
    }

    private static List<ConsistRailVehicle> VehiclesOf(IReadOnlyList<ScenarioNode> nodes, Consist consist)
    {
        return Scenario.GetServiceConsistVehicles(nodes, consist);
    }

    private static bool IsTargeted(ConsistRailVehicle vehicle)
    {
        return vehicle.UniqueNumber == TargetedNumber;
    }

    private HashSet<string> TargetedNumbers()
    {
        return _document
            .QuerySelectorAll("cDriverInstructionTarget RailVehicleNumber e")
            .Select(entry => entry.TextContent)
            .ToHashSet(StringComparer.Ordinal);
    }
}
