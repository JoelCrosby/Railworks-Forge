using System.Collections.Generic;

using RailworksForge.ViewModels;

namespace RailworksForge.Reports;

public sealed record AssetReportSource
{
    public required AssetReportSummary Summary { get; init; }

    public required List<MissingAssetItem> All { get; init; }

    public required List<MissingAssetItem> Filtered { get; init; }

    public required List<MissingAssetItem> Selected { get; init; }
}
