using System.Text.RegularExpressions;

using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Content;

// The game directory only changes on restart, so the catalogue is read once, the first time it's needed.
public sealed partial class ContentOriginService(Func<SteamDlcCatalogue> loadCatalogue) : IContentOriginService
{
    // Dovetail numbers its own routes, e.g. 00000105-0000-0000-0000-000000002023 with the release year at the end.
    // The game's DLC list stops at its last update, so this catches official routes released or left out since.
    [GeneratedRegex(@"^0{4}\d{4}-[0-9a-f]{4}-0000-0000-0{8}(0000|20\d\d)$", RegexOptions.IgnoreCase)]
    private static partial Regex DovetailRouteId();

    private readonly Lazy<SteamDlcCatalogue> _catalogue = new(loadCatalogue);

    public ContentOrigin ForRoute(Route route)
    {
        if (route.WorkshopId is not 0)
        {
            return ContentOrigin.FromWorkshop(route.WorkshopId);
        }

        if (_catalogue.Value.FindRoute(route.Id) is {} listed)
        {
            return listed;
        }

        var isDovetailRoute = DovetailRouteId().IsMatch(route.Id);

        return isDovetailRoute ? ContentOrigin.UnlistedDlc : ContentOrigin.None;
    }

    // Only MainContent.ap ships with the route. Other archives in the route folder are scenario packs from separate
    // add-ons, which are DLC on a DLC route but not the route's own add-on.
    public ContentOrigin ForScenario(Scenario scenario)
    {
        if (scenario.WorkshopId is not 0)
        {
            return ContentOrigin.FromWorkshop(scenario.WorkshopId);
        }

        if (_catalogue.Value.FindScenario(scenario.Route.Id, scenario.Id) is {} listed)
        {
            return listed;
        }

        return scenario.RouteArchive switch
        {
            ScenarioArchive.MainContent => ForRoute(scenario.Route),
            ScenarioArchive.Other => ForScenarioPack(scenario.Route),
            _ => ContentOrigin.None,
        };
    }

    public ContentOrigin ForProduct(string provider, string product)
    {
        return _catalogue.Value.FindProduct(provider, product) ?? ContentOrigin.None;
    }

    private ContentOrigin ForScenarioPack(Route route)
    {
        var routeOrigin = ForRoute(route);
        var isDlcRoute = routeOrigin.Source is ContentSource.Dlc;

        return isDlcRoute ? ContentOrigin.UnlistedDlc : routeOrigin;
    }
}
