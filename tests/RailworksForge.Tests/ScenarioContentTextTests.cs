using System.Globalization;

using Echoes;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;
using RailworksForge.Core.Scenarios;
using RailworksForge.Tests.Support;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests;

[Collection(GlobalStateCollection.Name)]
public sealed class ScenarioContentTextTests : IDisposable
{
    private readonly CultureInfo _previousCulture = TranslationProvider.Culture;

    public ScenarioContentTextTests()
    {
        TranslationProvider.SetCulture(CultureInfo.GetCultureInfo("en-GB"));
    }

    public void Dispose()
    {
        TranslationProvider.SetCulture(_previousCulture);
    }

    [Fact]
    public void Describe_ListsMissingProductsWithTheirSteamAddOnAndMissingFiles()
    {
        var class66Origin = ContentOrigin.FromDlc(new SteamAddOn(222558, "Class 66 Loco"));
        var status = new ScenarioContentStatus
        {
            ScenarioId = "scenario",
            Check = ScenarioContentCheck.Full,
            MissingProducts =
            [
                new MissingContentProduct(
                    new ProductId { Provider = "DTG", Product = "Class66Pack01" },
                    class66Origin),
                new MissingContentProduct(
                    new ProductId { Provider = "JustTrains", Product = "Class20" },
                    ContentOrigin.None),
            ],
            MissingBlueprints = [Blueprint(@"RailVehicles\Freight\Ballast.xml")],
        };

        var text = ScenarioContentText.Describe(status);

        Assert.Equal(
            """
            Not installed:
              DTG\Class66Pack01 (Steam add-on Class 66 Loco)
              JustTrains\Class20

            Files missing from installed products:
              RailVehicles\Freight\Ballast.xml
            """.ReplaceLineEndings(),
            text);
    }

    [Fact]
    public void Describe_QuickCheck_SaysItIsNotTheWholeList()
    {
        var status = new ScenarioContentStatus
        {
            ScenarioId = "scenario",
            Check = ScenarioContentCheck.Required,
            MissingBlueprints = Enumerable
                .Range(0, 10)
                .Select(index => Blueprint($@"RailVehicles\Wagon{index}.xml"))
                .ToList(),
        };

        var text = ScenarioContentText.Describe(status)!;

        Assert.Contains(@"RailVehicles\Wagon7.xml", text);
        Assert.DoesNotContain(@"RailVehicles\Wagon8.xml", text);
        Assert.Contains("and 2 more", text);
        Assert.EndsWith("Check scenarios reads every vehicle and object.", text);
    }

    [Fact]
    public void Describe_ExplainsAScenarioThatCouldNotBeChecked()
    {
        var status = new ScenarioContentStatus
        {
            ScenarioId = "scenario",
            Check = ScenarioContentCheck.Full,
            Error = "bad file",
        };

        Assert.Equal("The scenario could not be checked: bad file", ScenarioContentText.Describe(status));
    }

    [Fact]
    public void Describe_NothingMissing_HasNoTooltip()
    {
        var status = new ScenarioContentStatus { ScenarioId = "scenario", Check = ScenarioContentCheck.Full };

        Assert.Null(ScenarioContentText.Describe(status));
    }

    private static Blueprint Blueprint(string blueprintId)
    {
        return new Blueprint
        {
            BlueprintSetIdProvider = "Kuju",
            BlueprintSetIdProduct = "RailSimulator",
            BlueprintId = blueprintId,
        };
    }
}
