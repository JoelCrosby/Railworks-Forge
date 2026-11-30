using System.Text.Json;

using RailworksForge.Core.Common;
using RailworksForge.Core.Config;

using Serilog;

namespace RailworksForge.Core.Content;

// The game's own Steam DLC list. It is only as new as the last game update that shipped it, so content it doesn't
// list is unknown rather than not DLC.
public sealed class SteamDlcCatalogue
{
    private readonly Dictionary<string, ContentOrigin> _routes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ContentOrigin> _scenarios = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ContentOrigin> _products = new(StringComparer.OrdinalIgnoreCase);

    public static SteamDlcCatalogue Empty { get; } = new([]);

    private SteamDlcCatalogue(List<SteamDatabaseAddOn> addOns)
    {
        // Bundles, and collections such as Epic Journeys that the catalogue doesn't mark as bundles, repeat routes
        // that also have an add-on of their own, which names the route better.
        var orderedAddOns = addOns
            .OrderBy(addOn => addOn.Bundle)
            .ThenBy(addOn => addOn.ProvidedRoutes?.Count ?? 0);

        foreach (var entry in orderedAddOns)
        {
            var hasTitle = !string.IsNullOrWhiteSpace(entry.Title);
            var title = hasTitle ? entry.Title!.Trim() : null;
            var addOn = ContentOrigin.FromDlc(new SteamAddOn(entry.Id, title));

            foreach (var route in entry.ProvidedRoutes ?? [])
            {
                AddKey(_routes, route.Route, addOn);
            }

            foreach (var scenario in entry.ProvidedScenarios ?? [])
            {
                AddKey(_scenarios, ScenarioKey(scenario.Route, scenario.Scenario), addOn);
            }

            foreach (var blueprintSet in entry.ProvidedBlueprintSets ?? [])
            {
                AddKey(_products, ProductKey(blueprintSet.Provider, blueprintSet.Product), addOn);
            }
        }
    }

    public static SteamDlcCatalogue Parse(Stream stream)
    {
        var file = JsonSerializer.Deserialize(stream, SourceGenerationContext.Default.SteamDatabaseFile);

        return new SteamDlcCatalogue(file?.AddOns ?? []);
    }

    public static SteamDlcCatalogue Load(string path)
    {
        if (!File.Exists(path))
        {
            Log.Information("No Steam DLC catalogue at {Path}; only Workshop content will be identified", path);

            return Empty;
        }

        try
        {
            using var stream = File.OpenRead(path);

            return Parse(stream);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Could not read the Steam DLC catalogue at {Path}", path);

            return Empty;
        }
    }

    // The catalogue is read lazily on first use, so a failure here would otherwise be cached and fail every lookup.
    public static SteamDlcCatalogue LoadFromGame()
    {
        try
        {
            var expectedPath = Path.Join(Paths.GetGameDirectory(), "data", "steam", "database.json");
            var path = Paths.GetActualPathFromInsensitive(expectedPath) ?? expectedPath;

            return Load(path);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Could not find the Steam DLC catalogue");

            return Empty;
        }
    }

    public ContentOrigin? FindRoute(string routeId)
    {
        return _routes.GetValueOrDefault(routeId);
    }

    public ContentOrigin? FindScenario(string routeId, string scenarioId)
    {
        return _scenarios.GetValueOrDefault(ScenarioKey(routeId, scenarioId));
    }

    public ContentOrigin? FindProduct(string provider, string product)
    {
        return _products.GetValueOrDefault(ProductKey(provider, product));
    }

    private static void AddKey(Dictionary<string, ContentOrigin> lookup, string? key, ContentOrigin addOn)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        lookup.TryAdd(key.Trim(), addOn);
    }

    private static string ScenarioKey(string? routeId, string? scenarioId)
    {
        var hasBothIds = !string.IsNullOrWhiteSpace(routeId) && !string.IsNullOrWhiteSpace(scenarioId);

        return hasBothIds ? $"{routeId!.Trim()}/{scenarioId!.Trim()}" : string.Empty;
    }

    private static string ProductKey(string? provider, string? product)
    {
        var hasBothNames = !string.IsNullOrWhiteSpace(provider) && !string.IsNullOrWhiteSpace(product);

        return hasBothNames ? $"{provider!.Trim()}/{product!.Trim()}" : string.Empty;
    }
}
