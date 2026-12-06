using System.Diagnostics;
using System.Runtime.InteropServices;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Content;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;

using Serilog;

namespace RailworksForge.Core.ContentReports;

// Like the asset and scenario checks, nothing found earlier is trusted: packs may have been installed or removed
// outside the app since.
public sealed class ContentReportService(
    IContentOriginService origins,
    IScenarioService scenarios) : IContentReportService
{
    private const int MaxParallelReads = 4;

    public Task<ContentReport> BuildForRoute(
        Route route,
        bool includeRouteScenery,
        bool includeScenarios,
        IProgress<ContentReportProgress> progress,
        CancellationToken cancellationToken)
    {
        return Task.Run(
            () => BuildRouteReport(route, includeRouteScenery, includeScenarios, progress, cancellationToken),
            cancellationToken);
    }

    public Task<ContentReport> BuildForScenario(
        Scenario scenario,
        bool includeRouteScenery,
        IProgress<ContentReportProgress> progress,
        CancellationToken cancellationToken)
    {
        return Task.Run(
            () => BuildScenarioReport(scenario, includeRouteScenery, progress, cancellationToken),
            cancellationToken);
    }

    private async Task<ContentReport> BuildRouteReport(
        Route route,
        bool includeRouteScenery,
        bool includeScenarios,
        IProgress<ContentReportProgress> progress,
        CancellationToken cancellationToken)
    {
        var createdAt = DateTimeOffset.Now;
        var stopwatch = Stopwatch.StartNew();
        var users = new List<UserBlueprints>();
        var routeFilesRead = 0;
        IReadOnlyList<ContentReportFileError> unreadableRouteFiles = [];
        var scenariosRead = new ScenariosRead([], []);

        Cache.ClearAcquisitionStates();

        if (includeRouteScenery)
        {
            var routeScenery = await ReadRouteScenery(route, progress, cancellationToken);

            routeFilesRead = routeScenery.FilesRead;
            unreadableRouteFiles = routeScenery.Unreadable;
            users.Add(routeScenery.Blueprints);
        }

        if (includeScenarios)
        {
            var routeScenarios = scenarios.GetScenarios(route, cancellationToken);

            scenariosRead = await ReadScenarios(routeScenarios, progress, cancellationToken);
            users.AddRange(scenariosRead.Users);
        }

        var products = MatchSources(users, progress, cancellationToken);

        return new ContentReport
        {
            Subject = ContentReportSubject.Route,
            RouteName = route.Name,
            CreatedAt = createdAt,
            Duration = stopwatch.Elapsed,
            RouteFilesRead = routeFilesRead,
            ScenariosRead = scenariosRead.Users.Count,
            BlueprintCount = CountBlueprints(products),
            Products = products,
            Errors = scenariosRead.Errors,
            UnreadableRouteFiles = unreadableRouteFiles,
        };
    }

    private async Task<ContentReport> BuildScenarioReport(
        Scenario scenario,
        bool includeRouteScenery,
        IProgress<ContentReportProgress> progress,
        CancellationToken cancellationToken)
    {
        var createdAt = DateTimeOffset.Now;
        var stopwatch = Stopwatch.StartNew();
        var users = new List<UserBlueprints>();
        var routeFilesRead = 0;
        IReadOnlyList<ContentReportFileError> unreadableRouteFiles = [];

        Cache.ClearAcquisitionStates();

        if (includeRouteScenery)
        {
            var routeScenery = await ReadRouteScenery(scenario.Route, progress, cancellationToken);

            routeFilesRead = routeScenery.FilesRead;
            unreadableRouteFiles = routeScenery.Unreadable;
            users.Add(routeScenery.Blueprints);
        }

        var scenariosRead = await ReadScenarios([scenario], progress, cancellationToken);

        users.AddRange(scenariosRead.Users);

        var products = MatchSources(users, progress, cancellationToken);

        return new ContentReport
        {
            Subject = ContentReportSubject.Scenario,
            RouteName = scenario.Route.Name,
            ScenarioName = scenario.Name,
            CreatedAt = createdAt,
            Duration = stopwatch.Elapsed,
            RouteFilesRead = routeFilesRead,
            ScenariosRead = scenariosRead.Users.Count,
            BlueprintCount = CountBlueprints(products),
            Products = products,
            Errors = scenariosRead.Errors,
            UnreadableRouteFiles = unreadableRouteFiles,
        };
    }

    private static async Task<RouteSceneryRead> ReadRouteScenery(
        Route route,
        IProgress<ContentReportProgress> progress,
        CancellationToken cancellationToken)
    {
        var binFiles = PlacedBlueprintCollector.GetRouteBinFiles(route);
        var lastPercentage = -1;
        var startProgress = new ContentReportProgress
        {
            Stage = ContentReportStage.ReadingRouteFiles,
            Completed = 0,
            Total = binFiles.Count,
        };

        Report(progress, startProgress, cancellationToken);

        void ReportFileRead(int count, CancellationToken token)
        {
            var percentage = (int)(100L * count / binFiles.Count);
            var isNewPercentage = Interlocked.Exchange(ref lastPercentage, percentage) != percentage;

            if (isNewPercentage)
            {
                var fileProgress = new ContentReportProgress
                {
                    Stage = ContentReportStage.ReadingRouteFiles,
                    Completed = count,
                    Total = binFiles.Count,
                };

                Report(progress, fileProgress, token);
            }
        }

        var unreadable = new List<ContentReportFileError>();

        // One damaged tile shouldn't cost the whole report; what it places is left out and the file is named instead.
        void ReportFileFailed(string path, Exception exception)
        {
            Log.Warning(exception, "Could not read route file {Path}", path);

            var error = new ContentReportFileError(ReportPaths.Anonymise(path), ReportPaths.Anonymise(exception.Message));

            lock (unreadable)
            {
                unreadable.Add(error);
            }
        }

        var placements = await PlacedBlueprintCollector.ReadRouteFiles(
            binFiles,
            ReportFileRead,
            cancellationToken,
            ReportFileFailed);
        var blueprints = new List<Blueprint>(placements.Count);

        foreach (var placement in placements)
        {
            blueprints.Add(placement.Blueprint);
        }

        var user = new ContentUser(ContentUserKind.RouteScenery, route.Id, route.Name);

        unreadable.Sort(static (first, second) => StringComparer.OrdinalIgnoreCase.Compare(first.Path, second.Path));

        return new RouteSceneryRead(binFiles.Count, new UserBlueprints(user, blueprints, []), unreadable);
    }

    private static async Task<ScenariosRead> ReadScenarios(
        IReadOnlyList<Scenario> scenarios,
        IProgress<ContentReportProgress> progress,
        CancellationToken cancellationToken)
    {
        var placed = new HashSet<Blueprint>?[scenarios.Count];
        var failures = new string?[scenarios.Count];
        var completed = 0;
        var progressGate = new Lock();
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = MaxParallelReads,
        };
        var startProgress = new ContentReportProgress
        {
            Stage = ContentReportStage.ReadingScenarios,
            Completed = 0,
            Total = scenarios.Count,
        };

        Report(progress, startProgress, cancellationToken);

        await Parallel.ForAsync(0, scenarios.Count, options, async (index, token) =>
        {
            var scenario = scenarios[index];

            try
            {
                placed[index] = await PlacedBlueprintCollector.ReadScenario(scenario, token);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                Log.Warning(exception, "Could not read the content of scenario {Scenario}", scenario.Id);
                failures[index] = ReportPaths.Anonymise(exception.Message);
            }

            // Counted and reported under one lock so the updates are posted in order and the count never goes back.
            lock (progressGate)
            {
                completed++;

                var scenarioProgress = new ContentReportProgress
                {
                    Stage = ContentReportStage.ReadingScenarios,
                    Completed = completed,
                    Total = scenarios.Count,
                    CurrentName = scenario.Name,
                };

                Report(progress, scenarioProgress, token);
            }
        });

        var users = new List<UserBlueprints>(scenarios.Count);
        var errors = new List<ContentReportError>();

        for (var index = 0; index < scenarios.Count; index++)
        {
            var scenario = scenarios[index];

            if (failures[index] is {} message)
            {
                errors.Add(new ContentReportError(scenario.Id, scenario.Name, message));

                continue;
            }

            var user = new ContentUser(ContentUserKind.Scenario, scenario.Id, scenario.Name);

            users.Add(new UserBlueprints(user, placed[index]!, scenario.RequiredProducts));
        }

        return new ScenariosRead(users, errors);
    }

    private List<ContentReportProduct> MatchSources(
        List<UserBlueprints> users,
        IProgress<ContentReportProgress> progress,
        CancellationToken cancellationToken)
    {
        var accumulators = GroupByProduct(users);
        var matching = new MatchingProgress(progress, CountGroupedBlueprints(accumulators), cancellationToken);
        var products = new List<ContentReportProduct>(accumulators.Count);

        matching.Start();

        foreach (var accumulator in accumulators.Values)
        {
            cancellationToken.ThrowIfCancellationRequested();

            products.Add(Evaluate(accumulator, matching));
        }

        products.Sort(ContentReportProduct.ReportOrder);

        return products;
    }

    private static Dictionary<(string, string), ProductAccumulator> GroupByProduct(List<UserBlueprints> users)
    {
        var products = new Dictionary<(string, string), ProductAccumulator>(ProductKeyComparer.Instance);

        for (var userIndex = 0; userIndex < users.Count; userIndex++)
        {
            var (user, blueprints, declaredProducts) = users[userIndex];
            var kind = ToKinds(user.Kind);

            foreach (var blueprint in blueprints)
            {
                var key = (blueprint.BlueprintSetIdProvider, blueprint.BlueprintSetIdProduct);
                var accumulator = GetAccumulator(products, key, user, userIndex);
                var productBlueprints = accumulator.Blueprints;
                ref var kinds = ref CollectionsMarshal.GetValueRefOrAddDefault(productBlueprints, blueprint, out _);

                kinds |= kind;
            }

            // A scenario's properties can require a product it never places, and the scenario check reports such a
            // product as missing, so the report lists it too.
            foreach (var declared in declaredProducts)
            {
                var key = (declared.Provider, declared.Product);
                var accumulator = GetAccumulator(products, key, user, userIndex);

                accumulator.DeclaredBy |= kind;
            }
        }

        return products;
    }

    private static ProductAccumulator GetAccumulator(
        Dictionary<(string, string), ProductAccumulator> products,
        (string Provider, string Product) key,
        ContentUser user,
        int userIndex)
    {
        ref var accumulator = ref CollectionsMarshal.GetValueRefOrAddDefault(products, key, out var exists);

        if (!exists)
        {
            var product = new ProductId { Provider = key.Provider, Product = key.Product };

            accumulator = new ProductAccumulator(product);
        }

        var isNewUser = accumulator!.LastUserIndex != userIndex;

        if (isNewUser)
        {
            accumulator.LastUserIndex = userIndex;
            accumulator.Users.Add(user);
        }

        return accumulator;
    }

    private ContentReportProduct Evaluate(ProductAccumulator accumulator, MatchingProgress matching)
    {
        var product = accumulator.Product;
        var isFolderInstalled = IsProductFolderInstalled(product);
        var allMissing = new List<Blueprint>();
        var routeSceneryUsage = new UsageTally();
        var scenarioUsage = new UsageTally();

        foreach (var (blueprint, kinds) in accumulator.Blueprints)
        {
            var isFound = isFolderInstalled && blueprint.AcquisitionState is AcquisitionState.Found;
            var isUsedByRouteScenery = (kinds & UserKinds.RouteScenery) is not 0;
            var isUsedByScenarios = (kinds & UserKinds.Scenario) is not 0;

            if (!isFound)
            {
                allMissing.Add(blueprint);
            }

            if (isUsedByRouteScenery)
            {
                routeSceneryUsage.Add(blueprint, isFound);
            }

            if (isUsedByScenarios)
            {
                scenarioUsage.Add(blueprint, isFound);
            }

            matching.Advance();
        }

        allMissing.Sort(CompareBlueprintIds);

        var usageByKind = new List<ContentKindUsage>(2);

        var isDeclaredByRouteScenery = (accumulator.DeclaredBy & UserKinds.RouteScenery) is not 0;
        var isDeclaredByScenarios = (accumulator.DeclaredBy & UserKinds.Scenario) is not 0;

        AddUsage(usageByKind, ContentUserKind.RouteScenery, routeSceneryUsage, isDeclaredByRouteScenery);
        AddUsage(usageByKind, ContentUserKind.Scenario, scenarioUsage, isDeclaredByScenarios);

        var hasMissingBlueprints = allMissing.Count > 0;
        var status = ContentReportProduct.StatusFor(isFolderInstalled, hasMissingBlueprints);
        var origin = origins.ForProduct(product.Provider, product.Product);

        return new ContentReportProduct
        {
            Product = product,
            Status = status,
            Origin = origin,
            IsBaseGame = BaseGameProducts.Contains(product),
            BlueprintCount = accumulator.Blueprints.Count,
            MissingBlueprints = allMissing,
            UsedBy = accumulator.Users,
            UsageByKind = usageByKind,
        };
    }

    private static void AddUsage(
        List<ContentKindUsage> usageByKind,
        ContentUserKind kind,
        UsageTally tally,
        bool isDeclared)
    {
        var isUsed = tally.BlueprintCount > 0 || isDeclared;

        if (!isUsed)
        {
            return;
        }

        tally.Missing.Sort(CompareBlueprintIds);
        usageByKind.Add(new ContentKindUsage(kind, tally.BlueprintCount, tally.Missing));
    }

    private static bool IsProductFolderInstalled(ProductId product)
    {
        var hasProductName = product.Provider.Length > 0 && product.Product.Length > 0;

        if (!hasProductName)
        {
            return false;
        }

        var productPath = Path.Join(Paths.GetAssetsDirectory(), product.Provider, product.Product);

        return Paths.GetActualPathFromInsensitive(productPath) is not null;
    }

    private static int CountGroupedBlueprints(Dictionary<(string, string), ProductAccumulator> accumulators)
    {
        var count = 0;

        foreach (var accumulator in accumulators.Values)
        {
            count += accumulator.Blueprints.Count;
        }

        return count;
    }

    private static int CountBlueprints(List<ContentReportProduct> products)
    {
        var count = 0;

        foreach (var product in products)
        {
            count += product.BlueprintCount;
        }

        return count;
    }

    private static int CompareBlueprintIds(Blueprint first, Blueprint second)
    {
        return StringComparer.OrdinalIgnoreCase.Compare(first.BlueprintId, second.BlueprintId);
    }

    private static UserKinds ToKinds(ContentUserKind kind)
    {
        return kind is ContentUserKind.RouteScenery ? UserKinds.RouteScenery : UserKinds.Scenario;
    }

    private static void Report(
        IProgress<ContentReportProgress> progress,
        ContentReportProgress update,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        progress.Report(update);
    }

    [Flags]
    private enum UserKinds : byte
    {
        None = 0,
        RouteScenery = 1,
        Scenario = 2,
    }

    private sealed record UserBlueprints(
        ContentUser User,
        IReadOnlyCollection<Blueprint> Blueprints,
        IReadOnlyList<ProductId> DeclaredProducts);

    private sealed record RouteSceneryRead(
        int FilesRead,
        UserBlueprints Blueprints,
        IReadOnlyList<ContentReportFileError> Unreadable);

    private sealed record ScenariosRead(List<UserBlueprints> Users, List<ContentReportError> Errors);

    private sealed class ProductAccumulator(ProductId product)
    {
        public ProductId Product { get; } = product;

        public Dictionary<Blueprint, UserKinds> Blueprints { get; } = new(BlueprintComparer.IgnoreCase);

        public List<ContentUser> Users { get; } = [];

        public int LastUserIndex { get; set; } = -1;

        public UserKinds DeclaredBy { get; set; }
    }

    private sealed class UsageTally
    {
        public int BlueprintCount { get; private set; }

        public List<Blueprint> Missing { get; } = [];

        public void Add(Blueprint blueprint, bool isFound)
        {
            BlueprintCount++;

            if (!isFound)
            {
                Missing.Add(blueprint);
            }
        }
    }

    private sealed class MatchingProgress(
        IProgress<ContentReportProgress> progress,
        int total,
        CancellationToken cancellationToken)
    {
        private int _completed;
        private int _lastPercentage = -1;

        public void Start()
        {
            ReportCompleted();
        }

        public void Advance()
        {
            _completed++;

            var percentage = (int)(100L * _completed / total);

            if (percentage != _lastPercentage)
            {
                _lastPercentage = percentage;
                ReportCompleted();
            }
        }

        private void ReportCompleted()
        {
            var update = new ContentReportProgress
            {
                Stage = ContentReportStage.MatchingSources,
                Completed = _completed,
                Total = total,
            };

            Report(progress, update, cancellationToken);
        }
    }

    // Blueprints name their provider and product in whatever case the route author typed, and the game finds the
    // folder either way.
    private sealed class ProductKeyComparer : IEqualityComparer<(string, string)>
    {
        public static readonly ProductKeyComparer Instance = new();

        public bool Equals((string, string) x, (string, string) y)
        {
            var sameProvider = string.Equals(x.Item1, y.Item1, StringComparison.OrdinalIgnoreCase);
            var sameProduct = string.Equals(x.Item2, y.Item2, StringComparison.OrdinalIgnoreCase);

            return sameProvider && sameProduct;
        }

        public int GetHashCode((string, string) key)
        {
            var comparer = StringComparer.OrdinalIgnoreCase;
            var providerHash = comparer.GetHashCode(key.Item1 ?? string.Empty);
            var productHash = comparer.GetHashCode(key.Item2 ?? string.Empty);

            return HashCode.Combine(providerHash, productHash);
        }
    }
}
