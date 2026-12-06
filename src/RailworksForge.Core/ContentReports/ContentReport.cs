namespace RailworksForge.Core.ContentReports;

public enum ContentReportSubject
{
    Route,
    Scenario,
}

public sealed record ContentReportError(string ScenarioId, string ScenarioName, string Message);

// Path is relative to the game folder, or to the app's cache for a file read out of an archive.
public sealed record ContentReportFileError(string Path, string Message);

public sealed record ContentReport
{
    public required ContentReportSubject Subject { get; init; }

    public required string RouteName { get; init; }

    public string? ScenarioName { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required TimeSpan Duration { get; init; }

    public required int RouteFilesRead { get; init; }

    // Scenarios read successfully; the ones that could not be read are in Errors.
    public required int ScenariosRead { get; init; }

    public required int BlueprintCount { get; init; }

    public required IReadOnlyList<ContentReportProduct> Products { get; init; }

    public IReadOnlyList<ContentReportError> Errors { get; init; } = [];

    // Route scenery and track files that could not be read; what they place is missing from the report.
    public IReadOnlyList<ContentReportFileError> UnreadableRouteFiles { get; init; } = [];

    // Counts and statuses are recomputed, not filtered: route scenery and scenarios can use different blueprints of the
    // same product, so a product missing content for one may be complete for the other.
    public ContentReport WithUsers(bool includeRouteScenery, bool includeScenarios)
    {
        if (includeRouteScenery && includeScenarios)
        {
            return this;
        }

        var products = new List<ContentReportProduct>(Products.Count);
        var blueprintCount = 0;

        foreach (var product in Products)
        {
            if (product.ForUsers(includeRouteScenery, includeScenarios) is not {} narrowed)
            {
                continue;
            }

            products.Add(narrowed);
            blueprintCount += narrowed.BlueprintCount;
        }

        products.Sort(ContentReportProduct.ReportOrder);

        return this with
        {
            Products = products,
            BlueprintCount = blueprintCount,
        };
    }
}
