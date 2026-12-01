using System.Text;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Tests;

public sealed class ContentOriginServiceTests
{
    private const string DlcRouteId = "7094a88f-9e7f-42f2-82a3-a26d9d67cddd";
    private const string CollectedRouteId = "00000055-0000-0000-0000-000000002015";
    private const string DlcScenarioId = "78e78cf4-4cf5-4ad4-806b-a1a55e5a9a2a";
    private const string LocoAddOnScenarioId = "ca7b22eb-caf1-43fe-bd0d-dbe619dceb49";
    private const string UnlistedRouteId = "00000105-0000-0000-0000-000000002023";
    private const string OtherRouteId = "a1b2c3d4-0000-0000-0000-000000000000";

    private const string CatalogueJson = """
        {
            "addOns": [
                {
                    "id": 370960,
                    "title": "Train Simulator: Epic Journeys",
                    "bundle": false,
                    "providedRoutes": [
                        { "route": "00000055-0000-0000-0000-000000002015" },
                        { "route": "00000033-0000-0000-0000-000000002012" }
                    ],
                    "providedScenarios": [],
                    "providedBPSets": []
                },
                {
                    "id": 900001,
                    "title": "Welsh Bundle",
                    "bundle": true,
                    "providedRoutes": [{ "route": "7094a88f-9e7f-42f2-82a3-a26d9d67cddd" }],
                    "providedScenarios": [],
                    "providedBPSets": []
                },
                {
                    "id": 325956,
                    "title": "Return to Maerdy",
                    "bundle": false,
                    "providedRoutes": [{ "route": "7094a88f-9e7f-42f2-82a3-a26d9d67cddd" }],
                    "providedScenarios": [
                        { "scenario": "78e78cf4-4cf5-4ad4-806b-a1a55e5a9a2a", "route": "7094a88f-9e7f-42f2-82a3-a26d9d67cddd" }
                    ],
                    "providedBPSets": [{ "provider": "MichaelWhiteley", "product": "EEType3B" }]
                },
                {
                    "id": 277775,
                    "title": "Soldier Summit",
                    "bundle": false,
                    "providedRoutes": [{ "route": "00000055-0000-0000-0000-000000002015" }],
                    "providedScenarios": [],
                    "providedBPSets": []
                },
                {
                    "id": 325981,
                    "title": "",
                    "bundle": false,
                    "providedRoutes": [],
                    "providedScenarios": [
                        { "scenario": "ca7b22eb-caf1-43fe-bd0d-dbe619dceb49", "route": "7094a88f-9e7f-42f2-82a3-a26d9d67cddd" }
                    ],
                    "providedBPSets": []
                }
            ],
            "news": []
        }
        """;

    private readonly ContentOriginService _service = new(ParseCatalogue);

    [Fact]
    public void ForRoute_IsDlcWhenTheCatalogueProvidesIt()
    {
        var route = CreateRoute(DlcRouteId.ToUpperInvariant());

        var origin = _service.ForRoute(route);

        Assert.Equal(ContentSource.Dlc, origin.Source);
        Assert.Equal(325956, origin.SteamAppId);
        Assert.Equal("Return to Maerdy", origin.Title);
        Assert.Equal("steam://store/325956", origin.SteamUrl);
        Assert.Equal("https://store.steampowered.com/app/325956/", origin.SteamWebUrl);
    }

    [Fact]
    public void ForRoute_PrefersTheAddOnOverABundleThatRepeatsIt()
    {
        var route = CreateRoute(DlcRouteId);

        var origin = _service.ForRoute(route);

        Assert.Equal(325956, origin.SteamAppId);
    }

    [Fact]
    public void ForRoute_PrefersTheAddOnOverACollectionListedBeforeIt()
    {
        var route = CreateRoute(CollectedRouteId);

        var origin = _service.ForRoute(route);

        Assert.Equal(277775, origin.SteamAppId);
    }

    [Fact]
    public void ForRoute_IsWorkshopWhenItHasAWorkshopId()
    {
        var route = CreateRoute(DlcRouteId) with { WorkshopId = 2884911234 };

        var origin = _service.ForRoute(route);

        Assert.Equal(ContentSource.Workshop, origin.Source);
        Assert.Equal("steam://url/CommunityFilePage/2884911234", origin.SteamUrl);
        Assert.Equal("https://steamcommunity.com/sharedfiles/filedetails/?id=2884911234", origin.SteamWebUrl);
    }

    [Fact]
    public void ForRoute_IsNoneWhenTheCatalogueDoesNotListIt()
    {
        var route = CreateRoute(OtherRouteId);

        var origin = _service.ForRoute(route);

        Assert.Same(ContentOrigin.None, origin);
        Assert.Null(origin.SteamUrl);
        Assert.Null(origin.SteamWebUrl);
    }

    [Theory]
    [InlineData("00000105-0000-0000-0000-000000002023")]
    [InlineData("00000034-a000-0000-0000-000000002012")]
    [InlineData("00000034-f002-0000-0000-000000002015")]
    [InlineData("00000001-0000-0000-0000-000000000000")]
    public void ForRoute_IsUnlistedDlcWhenItHasADovetailRouteId(string routeId)
    {
        var route = CreateRoute(routeId);

        var origin = _service.ForRoute(route);

        Assert.Same(ContentOrigin.UnlistedDlc, origin);
        Assert.Null(origin.SteamUrl);
    }

    [Theory]
    [InlineData("a226ba71-6272-4568-ad2c-8a3a82d21584")]
    [InlineData("00000105-0000-0000-0001-000000002023")]
    [InlineData("0000010-0000-0000-0000-000000002023")]
    [InlineData("12345678-0000-0000-0000-999999999999")]
    [InlineData("00000105-0000-0000-0000-000000001999")]
    public void ForRoute_IsNoneForOtherRouteIds(string routeId)
    {
        var route = CreateRoute(routeId);

        var origin = _service.ForRoute(route);

        Assert.Equal(ContentSource.None, origin.Source);
    }

    [Fact]
    public void ForRoute_PrefersItsWorkshopIdOverADovetailRouteId()
    {
        var route = CreateRoute(UnlistedRouteId) with { WorkshopId = 42 };

        var origin = _service.ForRoute(route);

        Assert.Equal(ContentSource.Workshop, origin.Source);
    }

    [Fact]
    public void ForScenario_SharesTheRoutesSourceWhenPackedInItsMainContent()
    {
        var scenario = CreateScenario(DlcRouteId, "packed") with { RouteArchive = ScenarioArchive.MainContent };
        var unlistedScenario = CreateScenario(UnlistedRouteId, "packed") with { RouteArchive = ScenarioArchive.MainContent };

        var origin = _service.ForScenario(scenario);
        var unlistedOrigin = _service.ForScenario(unlistedScenario);

        Assert.Equal(325956, origin.SteamAppId);
        Assert.Same(ContentOrigin.UnlistedDlc, unlistedOrigin);
    }

    [Fact]
    public void ForScenario_IsUnnamedDlcWhenPackedInAnotherArchiveOnADlcRoute()
    {
        var scenario = CreateScenario(DlcRouteId, "loco-pack") with { RouteArchive = ScenarioArchive.Other };

        var origin = _service.ForScenario(scenario);

        Assert.Same(ContentOrigin.UnlistedDlc, origin);
        Assert.Null(origin.SteamUrl);
    }

    [Fact]
    public void ForScenario_IsNoneWhenPackedInAnotherArchiveOnAnUnknownRoute()
    {
        var scenario = CreateScenario(OtherRouteId, "pack") with { RouteArchive = ScenarioArchive.Other };

        var origin = _service.ForScenario(scenario);

        Assert.Equal(ContentSource.None, origin.Source);
    }

    [Fact]
    public void ForScenario_IsNoneWhenLooseOnADovetailRoute()
    {
        var scenario = CreateScenario(UnlistedRouteId, "user-made");

        var origin = _service.ForScenario(scenario);

        Assert.Equal(ContentSource.None, origin.Source);
    }

    [Fact]
    public void ForScenario_UsesTheAddOnThatProvidesTheScenario()
    {
        var scenario = CreateScenario(DlcRouteId, LocoAddOnScenarioId);

        var origin = _service.ForScenario(scenario);

        Assert.Equal(ContentSource.Dlc, origin.Source);
        Assert.Equal(325981, origin.SteamAppId);
        Assert.Null(origin.Title);
    }

    [Fact]
    public void ForScenario_PrefersItsOwnWorkshopIdOverADlcRoute()
    {
        var scenario = CreateScenario(DlcRouteId, DlcScenarioId) with { WorkshopId = 3001 };

        var origin = _service.ForScenario(scenario);

        Assert.Equal(ContentSource.Workshop, origin.Source);
        Assert.Equal(3001UL, origin.WorkshopId);
    }

    [Fact]
    public void ForScenario_IsNoneOnADlcRouteWhenTheCatalogueDoesNotListIt()
    {
        var scenario = CreateScenario(DlcRouteId, "user-made-scenario");

        var origin = _service.ForScenario(scenario);

        Assert.Equal(ContentSource.None, origin.Source);
    }

    [Fact]
    public void ForProduct_MatchesTheProviderAndProductIgnoringCase()
    {
        var dlcOrigin = _service.ForProduct("michaelwhiteley", "eetype3b");
        var otherOrigin = _service.ForProduct("MichaelWhiteley", "Other");

        Assert.Equal(ContentSource.Dlc, dlcOrigin.Source);
        Assert.Equal(ContentSource.None, otherOrigin.Source);
    }

    [Fact]
    public void Load_GivesAnEmptyCatalogueWhenTheFileIsMissing()
    {
        var path = Path.Join(Path.GetTempPath(), Guid.NewGuid().ToString(), "database.json");

        var catalogue = SteamDlcCatalogue.Load(path);

        Assert.Same(SteamDlcCatalogue.Empty, catalogue);
    }

    [Fact]
    public void Load_GivesAnEmptyCatalogueWhenTheFileIsNotValid()
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, "{ not json");

        try
        {
            var catalogue = SteamDlcCatalogue.Load(path);

            Assert.Same(SteamDlcCatalogue.Empty, catalogue);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Service_DoesNotReadTheCatalogueUntilItIsNeeded()
    {
        var loads = 0;
        var service = new ContentOriginService(() =>
        {
            loads++;

            return SteamDlcCatalogue.Empty;
        });

        var workshopOrigin = service.ForRoute(CreateRoute(DlcRouteId) with { WorkshopId = 1 });
        var loadsBeforeLookup = loads;
        service.ForProduct("a", "b");
        service.ForProduct("c", "d");

        Assert.Equal(ContentSource.Workshop, workshopOrigin.Source);
        Assert.Equal(0, loadsBeforeLookup);
        Assert.Equal(1, loads);
    }

    private static SteamDlcCatalogue ParseCatalogue()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(CatalogueJson));

        return SteamDlcCatalogue.Parse(stream);
    }

    private static Route CreateRoute(string id)
    {
        return new Route
        {
            Id = id,
            Name = "Route",
            RoutePropertiesPath = $"/routes/{id}/RouteProperties.xml",
            DirectoryPath = $"/routes/{id}",
            PackagingType = PackagingType.Unpacked,
        };
    }

    private static Scenario CreateScenario(string routeId, string scenarioId)
    {
        return new Scenario
        {
            Id = scenarioId,
            Route = CreateRoute(routeId),
            Name = "Scenario",
            Locomotive = "Locomotive",
            Duration = 60,
            Rating = 1,
            DirectoryPath = $"/routes/{routeId}/Scenarios/{scenarioId}",
            ScenarioPropertiesPath = $"/routes/{routeId}/Scenarios/{scenarioId}/ScenarioProperties.xml",
            AssetPath = AssetPath.Empty,
        };
    }
}
