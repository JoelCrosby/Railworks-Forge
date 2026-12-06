using System;

namespace RailworksForge.Reports;

public enum ContentReportFormat
{
    Markdown,
    Csv,
    Json,
    PlainText,
}

public enum ContentProductFilter
{
    All,
    OnlyMissing,
}

public enum ContentReportDetail
{
    ProductsOnly,
    WithMissingBlueprints,
    WithUsers,
}

[Flags]
public enum ContentReportColumns
{
    None = 0,
    Status = 1,
    Product = 2,
    Source = 4,
    StorePage = 8,
    BlueprintsUsed = 16,
    Missing = 32,
    UsedBy = 64,
    ProductFolder = 128,
    Default = Status | Product | Source | StorePage | BlueprintsUsed | Missing,
    All = Default | UsedBy | ProductFolder,
}

public sealed record ContentReportOptions
{
    public ContentReportFormat Format { get; init; } = ContentReportFormat.Markdown;

    public ContentProductFilter ProductFilter { get; init; } = ContentProductFilter.All;

    public bool LeaveOutBaseGame { get; init; }

    public ContentReportDetail Detail { get; init; } = ContentReportDetail.ProductsOnly;

    public ContentReportColumns Columns { get; init; } = ContentReportColumns.Default;

    public bool IncludeSummary { get; init; } = true;

    public bool IncludeRouteScenery { get; init; } = true;

    // A scenario report always includes its scenario, whatever this says.
    public bool IncludeScenarios { get; init; } = true;

    public string AppVersion { get; init; } = string.Empty;
}

public sealed record ContentReportCounts
{
    public required int Products { get; init; }

    public required int NotInstalled { get; init; }

    public required int PartlyInstalled { get; init; }

    public required int Installed { get; init; }

    public required int Blueprints { get; init; }

    public required int Listed { get; init; }
}
