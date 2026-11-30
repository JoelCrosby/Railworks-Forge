using System.Collections.Concurrent;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;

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

public class RouteAssetCheckService : IRouteAssetCheckService
{
    private const int MaxParallelReads = 4;

    public async Task<List<Blueprint>> FindMissingAssets(
        Route route,
        IProgress<AssetCheckProgress> progress,
        CancellationToken cancellationToken)
    {
        var blueprints = await GetRouteBlueprints(route, progress, cancellationToken);
        var missing = GetMissingAssets(blueprints, progress, cancellationToken);

        return missing;
    }

    private static async Task<List<Blueprint>> GetRouteBlueprints(
        Route route,
        IProgress<AssetCheckProgress> progress,
        CancellationToken cancellationToken)
    {
        var looseSceneryFiles = GetLooseBinFiles(route, "Scenery", true);
        var looseNetworkFiles = GetLooseBinFiles(route, "Networks", false);
        var looseFiles = looseSceneryFiles.Concat(looseNetworkFiles).ToList();
        var archivedFiles = GetArchivedBinFiles(route, looseFiles);
        var binFiles = looseFiles.Concat(archivedFiles).ToList();

        return await ReadBlueprintsFromBinaries(binFiles, progress, cancellationToken);
    }

    private static async Task<List<Blueprint>> ReadBlueprintsFromBinaries(
        List<string> binFiles,
        IProgress<AssetCheckProgress> progress,
        CancellationToken cancellationToken)
    {
        var results = new ConcurrentDictionary<Blueprint, byte>();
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
                    results.TryAdd(blueprint, byte.MinValue);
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

        return results.Keys.ToList();
    }

    private static async Task<HashSet<Blueprint>> ReadBinaryBlueprints(string path, CancellationToken cancellationToken)
    {
        var data = await File.ReadAllBytesAsync(path, cancellationToken);

        return PlacedBlueprintReader.Read(data);
    }

    private static List<Blueprint> GetMissingAssets(
        List<Blueprint> blueprints,
        IProgress<AssetCheckProgress> progress,
        CancellationToken cancellationToken)
    {
        var notFound = new List<Blueprint>();
        var lastPercentage = -1;

        for (var index = 0; index < blueprints.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var blueprint = blueprints[index];

            if (blueprint.AcquisitionState is not AcquisitionState.Found)
            {
                notFound.Add(blueprint);
            }

            var count = index + 1;
            var percentage = (int)(100L * count / blueprints.Count);

            if (percentage != lastPercentage)
            {
                lastPercentage = percentage;
                var blueprintProgress = new AssetCheckProgress
                {
                    Stage = AssetCheckStage.CheckingBlueprints,
                    Percentage = percentage,
                    Completed = count,
                    Total = blueprints.Count,
                };

                Report(progress, blueprintProgress, cancellationToken);
            }
        }

        return notFound.OrderBy(blueprint => blueprint.BlueprintSetIdProvider).ToList();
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

    // Loose files take precedence in game, so only archived files without a loose copy are extracted.
    private static List<string> GetArchivedBinFiles(Route route, List<string> looseFiles)
    {
        var archivePath = route.MainContentArchivePath;

        if (!File.Exists(archivePath))
        {
            return [];
        }

        var looseRelativePaths = looseFiles
            .Select(path => Path.GetRelativePath(route.DirectoryPath, path).Replace('\\', '/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return Archives.ExtractEntriesToCache(archivePath, entryPath =>
        {
            var normalisedPath = entryPath.Replace('\\', '/');
            var isBinary = normalisedPath.EndsWith(".bin", StringComparison.OrdinalIgnoreCase);
            var isScenery = normalisedPath.StartsWith("Scenery/", StringComparison.OrdinalIgnoreCase);
            var isNetwork = normalisedPath.StartsWith("Networks/", StringComparison.OrdinalIgnoreCase)
                && normalisedPath.Count(c => c == '/') is 1;
            var hasLooseCopy = looseRelativePaths.Contains(normalisedPath);

            return isBinary && (isScenery || isNetwork) && !hasLooseCopy;
        });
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
