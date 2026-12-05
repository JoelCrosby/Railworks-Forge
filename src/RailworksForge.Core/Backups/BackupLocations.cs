using RailworksForge.Core.Common;

namespace RailworksForge.Core.Backups;

public static class BackupLocations
{
    internal static string? RootOverride { get; set; }

    private static string Root => RootOverride ?? Path.Join(Paths.GetConfigurationFolder(), "backups");

    public static string ForScenario(string scenarioId)
    {
        return Path.Join(Root, "scenarios", scenarioId);
    }

    public static string ForRoute(string routeId)
    {
        return Path.Join(Root, "routes", routeId);
    }

    public static string ForPackage(string packageName)
    {
        return Path.Join(Root, "packages", packageName);
    }

    public static string ForFile(string fileName)
    {
        return Path.Join(Root, "files", fileName);
    }
}
