namespace RailworksForge.Core.ContentReports;

public enum ContentReportStage
{
    ReadingRouteFiles,
    ReadingScenarios,
    MatchingSources,
}

public sealed record ContentReportProgress
{
    public required ContentReportStage Stage { get; init; }

    public required int Completed { get; init; }

    public required int Total { get; init; }

    public string? CurrentName { get; init; }
}
