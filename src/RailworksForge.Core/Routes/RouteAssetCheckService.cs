using System.Diagnostics;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Content;

namespace RailworksForge.Core.Routes;

public enum AssetCheckStage
{
    ReadingFiles,
    CheckingBlueprints,
}

public record AssetCheckProgress
{
    public required AssetCheckStage Stage { get; init; }

    public required int Percentage { get; init; }

    public required int Completed { get; init; }

    public required int Total { get; init; }
}

public class RouteAssetCheckService(IContentOriginService origins) : IRouteAssetCheckService
{
    public async Task<RouteAssetCheckResult> CheckAssets(
        Route route,
        IProgress<AssetCheckProgress> progress,
        CancellationToken cancellationToken)
    {
        var checkedAt = DateTimeOffset.Now;
        var stopwatch = Stopwatch.StartNew();

        // Packs may have been installed outside the app since the last check, so nothing found earlier is trusted.
        Cache.ClearAcquisitionStates();

        var binFiles = PlacedBlueprintCollector.GetRouteBinFiles(route);
        var placements = await ReadBlueprintsFromBinaries(binFiles, progress, cancellationToken);
        var missing = GetMissingAssets(placements, origins, progress, cancellationToken);

        return new RouteAssetCheckResult
        {
            CheckedAt = checkedAt,
            Duration = stopwatch.Elapsed,
            FilesRead = binFiles.Count,
            BlueprintCount = placements.Count,
            Missing = missing,
        };
    }

    private static async Task<List<BlueprintPlacement>> ReadBlueprintsFromBinaries(
        List<string> binFiles,
        IProgress<AssetCheckProgress> progress,
        CancellationToken cancellationToken)
    {
        var lastPercentage = -1;

        void ReportFileRead(int count, CancellationToken token)
        {
            var percentage = (int)(100L * count / binFiles.Count);
            var isNewPercentage = Interlocked.Exchange(ref lastPercentage, percentage) != percentage;

            if (isNewPercentage)
            {
                var fileProgress = new AssetCheckProgress
                {
                    Stage = AssetCheckStage.ReadingFiles,
                    Percentage = percentage,
                    Completed = count,
                    Total = binFiles.Count,
                };

                Report(progress, fileProgress, token);
            }
        }

        return await PlacedBlueprintCollector.ReadRouteFiles(binFiles, ReportFileRead, cancellationToken);
    }

    internal static List<MissingAsset> GetMissingAssets(
        List<BlueprintPlacement> placements,
        IContentOriginService origins,
        IProgress<AssetCheckProgress> progress,
        CancellationToken cancellationToken)
    {
        var notFound = new List<MissingAsset>();
        var installedProducts = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var lastPercentage = -1;

        for (var index = 0; index < placements.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var (blueprint, routeFileCount) = placements[index];
            var isFound = blueprint.AcquisitionState is AcquisitionState.Found;

            if (!isFound)
            {
                var isProductInstalled = IsProductInstalled(blueprint, installedProducts);
                var reason = isProductInstalled
                    ? MissingAssetReason.FileMissing
                    : MissingAssetReason.ProductNotInstalled;
                var origin = origins.ForProduct(blueprint.BlueprintSetIdProvider, blueprint.BlueprintSetIdProduct);

                notFound.Add(new MissingAsset
                {
                    Blueprint = blueprint,
                    Reason = reason,
                    RouteFileCount = routeFileCount,
                    Origin = origin,
                });
            }

            var count = index + 1;
            var percentage = (int)(100L * count / placements.Count);

            if (percentage != lastPercentage)
            {
                lastPercentage = percentage;
                var blueprintProgress = new AssetCheckProgress
                {
                    Stage = AssetCheckStage.CheckingBlueprints,
                    Percentage = percentage,
                    Completed = count,
                    Total = placements.Count,
                };

                Report(progress, blueprintProgress, cancellationToken);
            }
        }

        return notFound
            .OrderBy(asset => asset.Blueprint.BlueprintSetIdProvider, StringComparer.OrdinalIgnoreCase)
            .ThenBy(asset => asset.Blueprint.BlueprintSetIdProduct, StringComparer.OrdinalIgnoreCase)
            .ThenBy(asset => asset.Blueprint.BlueprintId, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsProductInstalled(Blueprint blueprint, Dictionary<string, bool> installedProducts)
    {
        var hasProvider = !string.IsNullOrEmpty(blueprint.BlueprintSetIdProvider);
        var hasProduct = !string.IsNullOrEmpty(blueprint.BlueprintSetIdProduct);

        if (!hasProvider || !hasProduct)
        {
            return false;
        }

        var productPath = blueprint.ProductPath;

        if (!installedProducts.TryGetValue(productPath, out var isInstalled))
        {
            isInstalled = Paths.GetActualPathFromInsensitive(productPath) is not null;
            installedProducts[productPath] = isInstalled;
        }

        return isInstalled;
    }

    internal static List<string> GetRouteArchives(string routeDirectory)
    {
        return PlacedBlueprintCollector.GetRouteArchives(routeDirectory);
    }

    internal static bool IsRouteBinaryEntry(string normalisedPath)
    {
        return PlacedBlueprintCollector.IsRouteBinaryEntry(normalisedPath);
    }

    private static void Report(
        IProgress<AssetCheckProgress> progress,
        AssetCheckProgress update,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        progress.Report(update);
    }
}
