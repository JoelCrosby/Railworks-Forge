using System.Collections.Concurrent;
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
    private const int MaxParallelReads = 4;

    public async Task<RouteAssetCheckResult> CheckAssets(
        Route route,
        IProgress<AssetCheckProgress> progress,
        CancellationToken cancellationToken)
    {
        var checkedAt = DateTimeOffset.Now;
        var stopwatch = Stopwatch.StartNew();

        // Packs may have been installed outside the app since the last check, so nothing found earlier is trusted.
        Cache.ClearAcquisitionStates();

        var binFiles = GetRouteBinFiles(route);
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

    private static List<string> GetRouteBinFiles(Route route)
    {
        var looseSceneryFiles = GetLooseBinFiles(route, "Scenery", true);
        var looseNetworkFiles = GetLooseBinFiles(route, "Networks", false);
        var looseFiles = looseSceneryFiles.Concat(looseNetworkFiles).ToList();
        var archivedFiles = GetArchivedBinFiles(route, looseFiles);

        return looseFiles.Concat(archivedFiles).ToList();
    }

    private static async Task<List<BlueprintPlacement>> ReadBlueprintsFromBinaries(
        List<string> binFiles,
        IProgress<AssetCheckProgress> progress,
        CancellationToken cancellationToken)
    {
        var results = new ConcurrentDictionary<Blueprint, int>();
        var processedCount = 0;
        var lastPercentage = -1;
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = MaxParallelReads,
        };

        await Parallel.ForEachAsync(binFiles, options, async (path, token) =>
        {
            try
            {
                foreach (var blueprint in await ReadBinaryBlueprints(path, token))
                {
                    results.AddOrUpdate(blueprint, 1, static (_, count) => count + 1);
                }

                var count = Interlocked.Increment(ref processedCount);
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
            catch (Exception e) when (e is not OperationCanceledException)
            {
                throw new IOException($"Unable to check {path}", e);
            }
        });

        return results.Select(result => new BlueprintPlacement(result.Key, result.Value)).ToList();
    }

    private static async Task<HashSet<Blueprint>> ReadBinaryBlueprints(string path, CancellationToken cancellationToken)
    {
        var data = await File.ReadAllBytesAsync(path, cancellationToken);

        return PlacedBlueprintReader.Read(data);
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

    private static List<string> GetLooseBinFiles(Route route, string directory, bool allDirectories)
    {
        var absolutePath = Paths.GetActualPathFromInsensitive(Path.Join(route.DirectoryPath, directory));
        var searchOption = allDirectories ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;

        if (absolutePath is null)
        {
            return [];
        }

        return Directory.EnumerateFiles(absolutePath, "*.bin", searchOption).ToList();
    }

    // Loose files take precedence in game, so only archived files without a loose copy are extracted,
    // and a file in more than one archive is read once, from the first archive that holds it.
    private static List<string> GetArchivedBinFiles(Route route, List<string> looseFiles)
    {
        var coveredPaths = looseFiles
            .Select(path => Path.GetRelativePath(route.DirectoryPath, path).Replace('\\', '/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var files = new List<string>();

        foreach (var archivePath in GetRouteArchives(route.DirectoryPath))
        {
            var extracted = Archives.ExtractEntriesToCache(archivePath, entryPath =>
            {
                var normalisedPath = entryPath.Replace('\\', '/');

                return IsRouteBinaryEntry(normalisedPath) && coveredPaths.Add(normalisedPath);
            });

            files.AddRange(extracted);
        }

        return files;
    }

    // Every archive in the route folder adds to the route, with MainContent.ap read first.
    internal static List<string> GetRouteArchives(string routeDirectory)
    {
        if (!Directory.Exists(routeDirectory))
        {
            return [];
        }

        return Paths
            .EnumerateArchives(routeDirectory)
            .OrderBy(path => !Path.GetFileName(path).Equals("MainContent.ap", StringComparison.OrdinalIgnoreCase))
            .ThenBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    internal static bool IsRouteBinaryEntry(string normalisedPath)
    {
        var isBinary = normalisedPath.EndsWith(".bin", StringComparison.OrdinalIgnoreCase);
        var isScenery = normalisedPath.StartsWith("Scenery/", StringComparison.OrdinalIgnoreCase);
        var isNetwork = normalisedPath.StartsWith("Networks/", StringComparison.OrdinalIgnoreCase)
            && normalisedPath.AsSpan().Count('/') is 1;

        return isBinary && (isScenery || isNetwork);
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

internal readonly record struct BlueprintPlacement(Blueprint Blueprint, int RouteFileCount);
