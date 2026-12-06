using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;

namespace RailworksForge.Core.ContentReports;

public enum ProductStatus
{
    Installed,
    PartlyInstalled,
    NotInstalled,
}

// What the users of one kind use from a product, so a report can be narrowed to them without reading again.
public sealed record ContentKindUsage(
    ContentUserKind Kind,
    int BlueprintCount,
    IReadOnlyList<Blueprint> MissingBlueprints);

public sealed record ContentReportProduct
{
    public static readonly Comparison<ContentReportProduct> ReportOrder = CompareForReport;

    public required ProductId Product { get; init; }

    public required ProductStatus Status { get; init; }

    public required ContentOrigin Origin { get; init; }

    public required bool IsBaseGame { get; init; }

    public required int BlueprintCount { get; init; }

    public required IReadOnlyList<Blueprint> MissingBlueprints { get; init; }

    public required IReadOnlyList<ContentUser> UsedBy { get; init; }

    public IReadOnlyList<ContentKindUsage> UsageByKind { get; init; } = [];

    public bool IsMissingContent => Status is not ProductStatus.Installed;

    internal ContentReportProduct? ForUsers(bool includeRouteScenery, bool includeScenarios)
    {
        if (includeRouteScenery && includeScenarios)
        {
            return this;
        }

        if (!includeRouteScenery && !includeScenarios)
        {
            return null;
        }

        var kind = includeRouteScenery ? ContentUserKind.RouteScenery : ContentUserKind.Scenario;
        var usage = FindUsage(kind);

        if (usage is null)
        {
            return null;
        }

        var users = new List<ContentUser>(UsedBy.Count);

        foreach (var user in UsedBy)
        {
            if (user.Kind == kind)
            {
                users.Add(user);
            }
        }

        var isFolderInstalled = Status is not ProductStatus.NotInstalled;
        var hasMissingBlueprints = usage.MissingBlueprints.Count > 0;
        var status = StatusFor(isFolderInstalled, hasMissingBlueprints);

        return this with
        {
            Status = status,
            BlueprintCount = usage.BlueprintCount,
            MissingBlueprints = usage.MissingBlueprints,
            UsedBy = users,
            UsageByKind = [usage],
        };
    }

    internal static ProductStatus StatusFor(bool isFolderInstalled, bool hasMissingBlueprints)
    {
        if (!isFolderInstalled)
        {
            return ProductStatus.NotInstalled;
        }

        return hasMissingBlueprints ? ProductStatus.PartlyInstalled : ProductStatus.Installed;
    }

    private ContentKindUsage? FindUsage(ContentUserKind kind)
    {
        foreach (var usage in UsageByKind)
        {
            if (usage.Kind == kind)
            {
                return usage;
            }
        }

        return null;
    }

    private static int CompareForReport(ContentReportProduct first, ContentReportProduct second)
    {
        var byStatus = StatusRank(first.Status).CompareTo(StatusRank(second.Status));

        if (byStatus is not 0)
        {
            return byStatus;
        }

        var byProvider = StringComparer.OrdinalIgnoreCase.Compare(first.Product.Provider, second.Product.Provider);

        if (byProvider is not 0)
        {
            return byProvider;
        }

        return StringComparer.OrdinalIgnoreCase.Compare(first.Product.Product, second.Product.Product);
    }

    private static int StatusRank(ProductStatus status)
    {
        return status switch
        {
            ProductStatus.NotInstalled => 0,
            ProductStatus.PartlyInstalled => 1,
            _ => 2,
        };
    }
}
