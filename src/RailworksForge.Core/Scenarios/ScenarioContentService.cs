using System.Collections.Concurrent;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Content;
using RailworksForge.Core.Routes;

using Serilog;

namespace RailworksForge.Core.Scenarios;

// Nothing is kept between checks: each check looks at the Assets folder as it is now, so content installed or removed
// since is never reported from an old answer.
public sealed class ScenarioContentService(IContentOriginService origins) : IScenarioContentService
{
    private const int MaxParallelReads = 4;

    // Quick Drive templates have no Scenario.bin; their consists are in the save the game starts them from.
    private static readonly string[] StateFilenames = ["Scenario.bin", "InitialSave.bin"];

    public List<ScenarioContentStatus> CheckRequiredContent(
        IReadOnlyList<Scenario> scenarios,
        CancellationToken cancellationToken)
    {
        Cache.ClearAcquisitionStates();

        var installed = new InstalledProducts();
        var statuses = new List<ScenarioContentStatus>(scenarios.Count);

        foreach (var scenario in scenarios)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var locomotives = scenario.Consists.Select(ToBlueprint).OfType<Blueprint>();

            statuses.Add(Evaluate(scenario, ScenarioContentCheck.Required, locomotives, installed));
        }

        return statuses;
    }

    public async Task<List<ScenarioContentStatus>> CheckAllContent(
        IReadOnlyList<Scenario> scenarios,
        IProgress<ScenarioContentProgress> progress,
        CancellationToken cancellationToken)
    {
        Cache.ClearAcquisitionStates();

        var installed = new InstalledProducts();
        var statuses = new ScenarioContentStatus[scenarios.Count];
        var completed = 0;
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = MaxParallelReads,
        };

        await Parallel.ForAsync(0, scenarios.Count, options, async (index, token) =>
        {
            var status = await CheckScenario(scenarios[index], installed, token);
            var count = Interlocked.Increment(ref completed);

            statuses[index] = status;
            progress.Report(
                new ScenarioContentProgress { Completed = count, Total = scenarios.Count, Status = status });
        });

        return statuses.ToList();
    }

    private async Task<ScenarioContentStatus> CheckScenario(
        Scenario scenario,
        InstalledProducts installed,
        CancellationToken cancellationToken)
    {
        try
        {
            var blueprints = await ReadPlacedBlueprints(scenario, cancellationToken);

            return Evaluate(scenario, ScenarioContentCheck.Full, blueprints, installed);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.Warning(exception, "Could not check the content of scenario {Scenario}", scenario.Id);

            return new ScenarioContentStatus
            {
                ScenarioId = scenario.Id,
                Check = ScenarioContentCheck.Full,
                Error = exception.Message,
            };
        }
    }

    private static async Task<HashSet<Blueprint>> ReadPlacedBlueprints(
        Scenario scenario,
        CancellationToken cancellationToken)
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

    // A scenario without either file, such as an unfinished one, is judged by the locomotives its properties list.
    private static async Task<byte[]?> ReadStateFile(Scenario scenario, CancellationToken cancellationToken)
    {
        foreach (var filename in StateFilenames)
        {
            if (Paths.GetActualPathFromInsensitive(Path.Join(scenario.DirectoryPath, filename)) is {} loosePath)
            {
                return await File.ReadAllBytesAsync(loosePath, cancellationToken);
            }

            foreach (var archive in RouteAssetCheckService.GetRouteArchives(scenario.Route.DirectoryPath))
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
            : Directory.EnumerateFiles(looseDirectory, "*.bin", SearchOption.AllDirectories).ToList();
        var coveredTiles = looseTiles
            .Select(path => Path.GetRelativePath(looseDirectory!, path).Replace('\\', '/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var archivedPrefix = $"Scenarios/{scenario.Id}/Scenery/";
        var tiles = new List<string>(looseTiles);

        foreach (var archive in RouteAssetCheckService.GetRouteArchives(scenario.Route.DirectoryPath))
        {
            tiles.AddRange(Archives.ExtractEntriesToCache(archive, entryPath =>
            {
                var normalisedPath = entryPath.Replace('\\', '/');
                var isTile = normalisedPath.StartsWith(archivedPrefix, StringComparison.OrdinalIgnoreCase)
                    && normalisedPath.EndsWith(".bin", StringComparison.OrdinalIgnoreCase);

                return isTile && coveredTiles.Add(normalisedPath[archivedPrefix.Length..]);
            }));
        }

        return tiles;
    }

    private ScenarioContentStatus Evaluate(
        Scenario scenario,
        ScenarioContentCheck check,
        IEnumerable<Blueprint> blueprints,
        InstalledProducts installed)
    {
        var missingProducts = new List<ProductId>();
        var missingBlueprints = new List<Blueprint>();
        var checkedBlueprints = new HashSet<Blueprint>(BlueprintComparer.IgnoreCase);

        foreach (var product in scenario.RequiredProducts)
        {
            if (!installed.Contains(product) && !missingProducts.Contains(product))
            {
                missingProducts.Add(product);
            }
        }

        foreach (var blueprint in blueprints)
        {
            var isFirstSighting = checkedBlueprints.Add(blueprint);

            if (!isFirstSighting || blueprint.AcquisitionState is AcquisitionState.Found)
            {
                continue;
            }

            var product = new ProductId
            {
                Provider = blueprint.BlueprintSetIdProvider,
                Product = blueprint.BlueprintSetIdProduct,
            };
            var hasProductName = product.Provider.Length > 0 && product.Product.Length > 0;
            var isProductMissing = hasProductName && !installed.Contains(product);

            if (!isProductMissing)
            {
                missingBlueprints.Add(blueprint);
            }
            else if (!missingProducts.Contains(product))
            {
                missingProducts.Add(product);
            }
        }

        return new ScenarioContentStatus
        {
            ScenarioId = scenario.Id,
            Check = check,
            MissingProducts = missingProducts.ConvertAll(Describe),
            MissingBlueprints = missingBlueprints,
        };
    }

    private MissingContentProduct Describe(ProductId product)
    {
        var origin = origins.ForProduct(product.Provider, product.Product);

        return new MissingContentProduct(product, origin);
    }

    // A consist is also a Blueprint subclass, which wouldn't compare equal to the same blueprint read elsewhere.
    private static Blueprint? ToBlueprint(Blueprint consist)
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

    private sealed class InstalledProducts
    {
        private readonly ConcurrentDictionary<ProductId, bool> _products = new();

        public bool Contains(ProductId product)
        {
            return _products.GetOrAdd(product, static product => IsInstalled(product));
        }

        private static bool IsInstalled(ProductId product)
        {
            var productPath = Path.Join(Paths.GetAssetsDirectory(), product.Provider, product.Product);

            return Paths.GetActualPathFromInsensitive(productPath) is not null;
        }
    }
}
