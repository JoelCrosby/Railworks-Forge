using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.ContentReports;

public interface IContentReportService
{
    Task<ContentReport> BuildForRoute(Route route, bool includeRouteScenery, bool includeScenarios, IProgress<ContentReportProgress> progress, CancellationToken cancellationToken);

    Task<ContentReport> BuildForScenario(Scenario scenario, bool includeRouteScenery, IProgress<ContentReportProgress> progress, CancellationToken cancellationToken);
}
