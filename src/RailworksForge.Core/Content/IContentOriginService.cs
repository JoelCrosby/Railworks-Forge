using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Content;

public interface IContentOriginService
{
    ContentOrigin ForRoute(Route route);

    ContentOrigin ForScenario(Scenario scenario);

    ContentOrigin ForProduct(string provider, string product);
}
