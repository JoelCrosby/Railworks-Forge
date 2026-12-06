using System.Collections.Concurrent;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Routes;

internal readonly record struct BlueprintPlacement(Blueprint Blueprint, int RouteFileCount);

// What the route's scenery and track place is read from its .bin files; what a scenario places from its state file and
// its own scenery tiles. Each read belongs to one user, so callers can tell who placed what.
internal static class PlacedBlueprintCollector
{
    private const int MaxParallelReads = 4;

    // Quick Drive templates have no Scenario.bin; their consists are in the save the game starts them from.
    private static readonly string[] StateFilenames = ["Scenario.bin", "InitialSave.bin"];

    public static List<string> GetRouteBinFiles(Route route)
    {
        var looseSceneryFiles = GetLooseBinFiles(route, "Scenery", true);
        var looseNetworkFiles = GetLooseBinFiles(route, "Networks", false);
        var looseFiles = looseSceneryFiles.Concat(looseNetworkFiles).ToList();
        var coveredPaths = GetRelativePaths(route.DirectoryPath, looseFiles);
        var archivedFiles = ExtractArchivedFiles(route.DirectoryPath, string.Empty, IsRouteBinaryEntry, coveredPaths);

        return looseFiles.Concat(archivedFiles).ToList();
    }

    // fileRead is told how many files have been read and the whole percentage that makes, once per new percentage,
    // with the token of the read that finished. Without fileFailed, a file that can't be read fails the whole read;
    // with it, that file is reported and skipped.
    public static async Task<List<BlueprintPlacement>> ReadRouteFiles(
        List<string> binFiles,
        Action<int, int, CancellationToken> fileRead,
        CancellationToken cancellationToken,
        Action<string, Exception>? fileFailed = null)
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
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                if (fileFailed is null)
                {
                    throw new IOException($"Unable to check {path}", e);
                }

                fileFailed(path, e);
            }

            var count = Interlocked.Increment(ref processedCount);

            if (PercentageGate.TryAdvance(ref lastPercentage, count, binFiles.Count, out var percentage))
            {
                fileRead(count, percentage, token);
            }
        });

        return results.Select(result => new BlueprintPlacement(result.Key, result.Value)).ToList();
    }

    public static async Task<HashSet<Blueprint>> ReadScenario(Scenario scenario, CancellationToken cancellationToken)
    {
        var stateData = await ReadStateFile(scenario, cancellationToken);
        var blueprints = stateData is null
            ? scenario.Consists.Select(ToBlueprint).OfType<Blueprint>().ToHashSet()
            : PlacedBlueprintReader.Read(stateData, PlacedBlueprintReader.Scenario);

        foreach (var tile in GetSceneryTiles(scenario))
        {
            var tileData = await File.ReadAllBytesAsync(tile, cancellationToken);

            blueprints.UnionWith(PlacedBlueprintReader.Read(tileData, PlacedBlueprintReader.Scenario));
        }

        return blueprints;
    }

    // A consist is also a Blueprint subclass, which wouldn't compare equal to the same blueprint read elsewhere.
    public static Blueprint? ToBlueprint(Blueprint consist)
    {
        if (string.IsNullOrWhiteSpace(consist.BlueprintId))
        {
            return null;
        }

        return new Blueprint
        {
            BlueprintSetIdProvider = consist.BlueprintSetIdProvider,
            BlueprintSetIdProduct = consist.BlueprintSetIdProduct,
            BlueprintId = consist.BlueprintId,
        };
    }

    public static bool IsRouteBinaryEntry(string normalisedPath)
    {
        var isBinary = normalisedPath.EndsWith(".bin", StringComparison.OrdinalIgnoreCase);
        var isScenery = normalisedPath.StartsWith("Scenery/", StringComparison.OrdinalIgnoreCase);
        var isNetwork = normalisedPath.StartsWith("Networks/", StringComparison.OrdinalIgnoreCase)
            && normalisedPath.AsSpan().Count('/') is 1;

        return isBinary && (isScenery || isNetwork);
    }

    private static async Task<HashSet<Blueprint>> ReadBinaryBlueprints(string path, CancellationToken cancellationToken)
    {
        var data = await File.ReadAllBytesAsync(path, cancellationToken);

        return PlacedBlueprintReader.Read(data);
    }

    private static List<string> GetLooseBinFiles(Route route, string directory, bool allDirectories)
    {
        var absolutePath = Paths.GetActualPathFromInsensitive(Path.Join(route.DirectoryPath, directory));
        var options = allDirectories ? Paths.AccessibleEntriesRecursive : Paths.AccessibleEntries;

        if (absolutePath is null)
        {
            return [];
        }

        return Directory.EnumerateFiles(absolutePath, "*.bin", options).ToList();
    }

    // Loose files take precedence in game, so only archived files under the prefix without a loose copy are
    // extracted, and a file in more than one archive is read once, from the first archive that holds it. Covered
    // paths are relative to the prefix.
    private static List<string> ExtractArchivedFiles(
        string routeDirectory,
        string prefix,
        Func<string, bool> isWanted,
        HashSet<string> coveredPaths)
    {
        var files = new List<string>();

        foreach (var archivePath in Archives.GetRouteArchives(routeDirectory))
        {
            var extracted = Archives.ExtractEntriesToCache(archivePath, entryPath =>
            {
                var normalisedPath = entryPath.Replace('\\', '/');
                var isUnderPrefix = normalisedPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

                return isUnderPrefix && isWanted(normalisedPath) && coveredPaths.Add(normalisedPath[prefix.Length..]);
            });

            files.AddRange(extracted);
        }

        return files;
    }

    private static HashSet<string> GetRelativePaths(string directory, List<string> files)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files)
        {
            paths.Add(Path.GetRelativePath(directory, file).Replace('\\', '/'));
        }

        return paths;
    }

    private static bool IsBinaryEntry(string normalisedPath)
    {
        return normalisedPath.EndsWith(".bin", StringComparison.OrdinalIgnoreCase);
    }

    // A scenario without either file, such as an unfinished one, is judged by the locomotives its properties list.
    private static async Task<byte[]?> ReadStateFile(Scenario scenario, CancellationToken cancellationToken)
    {
        foreach (var filename in StateFilenames)
        {
            if (Paths.GetActualPathFromInsensitive(Path.Join(scenario.DirectoryPath, filename)) is {} loosePath)
            {
                return await File.ReadAllBytesAsync(loosePath, cancellationToken);
            }

            foreach (var archive in Archives.GetRouteArchives(scenario.Route.DirectoryPath))
            {
                if (Archives.ReadFileBytes(archive, $"Scenarios/{scenario.Id}/{filename}") is {} archived)
                {
                    return archived;
                }
            }
        }

        return null;
    }

    // Objects a scenario places are saved in its own Scenery folder, loose or in a route archive; a loose tile is the
    // one the game loads over an archived tile of the same name.
    private static List<string> GetSceneryTiles(Scenario scenario)
    {
        var looseDirectory = Paths.GetActualPathFromInsensitive(Path.Join(scenario.DirectoryPath, "Scenery"));
        var looseTiles = looseDirectory is null
            ? []
            : Directory.EnumerateFiles(looseDirectory, "*.bin", Paths.AccessibleEntriesRecursive).ToList();
        var coveredTiles = GetRelativePaths(looseDirectory ?? scenario.DirectoryPath, looseTiles);
        var archivedPrefix = $"Scenarios/{scenario.Id}/Scenery/";
        var archivedTiles = ExtractArchivedFiles(
            scenario.Route.DirectoryPath,
            archivedPrefix,
            IsBinaryEntry,
            coveredTiles);

        return [..looseTiles, ..archivedTiles];
    }
}
