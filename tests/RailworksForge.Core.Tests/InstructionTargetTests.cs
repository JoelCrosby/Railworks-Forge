using AngleSharp.Dom;

using RailworksForge.Core.Common;
using RailworksForge.Core.Consists.Commands;

namespace RailworksForge.Core.Tests;

public class InstructionTargetTests
{
    // The express's driver collects wagon W1 and calls at its own vehicle E2; the freight's driver targets its own
    // wagon W2. Both consists have a vehicle numbered 10.
    private const string ScenarioXml = """
        <cRecordSet xmlns:d="http://www.kuju.com/TnT/2003/Delta">
            <Record>
                <cConsist d:id="1">
                    <RailVehicles>
                        <cOwnedEntity d:id="11"><UniqueNumber d:type="cDeltaString">E1</UniqueNumber></cOwnedEntity>
                        <cOwnedEntity d:id="12"><UniqueNumber d:type="cDeltaString">10</UniqueNumber></cOwnedEntity>
                        <cOwnedEntity d:id="13"><UniqueNumber d:type="cDeltaString">E2</UniqueNumber></cOwnedEntity>
                    </RailVehicles>
                    <Driver><cDriver>
                        <cDriverInstructionTarget><RailVehicleNumber><e d:type="cDeltaString">W1</e></RailVehicleNumber></cDriverInstructionTarget>
                        <cDriverInstructionTarget><RailVehicleNumber><e d:type="cDeltaString">E2</e><e d:type="cDeltaString">10</e></RailVehicleNumber></cDriverInstructionTarget>
                    </cDriver></Driver>
                </cConsist>
                <cConsist d:id="2">
                    <RailVehicles>
                        <cOwnedEntity d:id="21"><UniqueNumber d:type="cDeltaString">W1</UniqueNumber></cOwnedEntity>
                        <cOwnedEntity d:id="22"><UniqueNumber d:type="cDeltaString">W2</UniqueNumber></cOwnedEntity>
                        <cOwnedEntity d:id="23"><UniqueNumber d:type="cDeltaString">10</UniqueNumber></cOwnedEntity>
                    </RailVehicles>
                    <Driver><cDriver>
                        <cDriverInstructionTarget><RailVehicleNumber><e d:type="cDeltaString">W2</e></RailVehicleNumber></cDriverInstructionTarget>
                    </cDriver></Driver>
                </cConsist>
            </Record>
        </cRecordSet>
        """;

    private readonly IDocument _document = XmlParser.ParseDocument(ScenarioXml);

    [Fact]
    public void RemovingAVehicleAnotherDriverTargets_ReportsIt()
    {
        var orphaned = ServiceVehicleUpdates.FindTargetsOrphanedByRemoving(_document, [Vehicle("21")], []);

        Assert.Equal(["W1"], orphaned);
    }

    [Fact]
    public void RemovingAVehicleItsOwnDriverTargets_ReportsIt()
    {
        var orphaned = ServiceVehicleUpdates.FindTargetsOrphanedByRemoving(_document, [Vehicle("13")], []);

        Assert.Equal(["E2"], orphaned);
    }

    [Fact]
    public void RemovingAVehicleWhoseNumberAnotherVehicleStillHas_ReportsNothing()
    {
        var orphaned = ServiceVehicleUpdates.FindTargetsOrphanedByRemoving(_document, [Vehicle("12")], []);

        Assert.Empty(orphaned);
    }

    [Fact]
    public void RemovingAnUntargetedVehicle_ReportsNothing()
    {
        var orphaned = ServiceVehicleUpdates.FindTargetsOrphanedByRemoving(_document, [Vehicle("11")], []);

        Assert.Empty(orphaned);
    }

    [Fact]
    public void RemovingAConsist_IgnoresTheInstructionsThatGoWithIt()
    {
        var freight = Consist("2");
        var vehicles = ConsistVehicleElements.GetVehicles(freight);

        var orphaned = ServiceVehicleUpdates.FindTargetsOrphanedByRemoving(_document, vehicles, [freight]);

        // W2 is only targeted by the freight's own driver, which is deleted with it.
        Assert.Equal(["W1"], orphaned);
    }

    private IElement Vehicle(string id)
    {
        return _document.QuerySelectorAll("cOwnedEntity").Single(element => element.GetAttribute("d:id") == id);
    }

    private IElement Consist(string id)
    {
        return _document.QuerySelectorAll("cConsist").Single(element => element.GetAttribute("d:id") == id);
    }
}
