using System.Runtime.Versioning;
using System.Text.RegularExpressions;

using Microsoft.Win32;

using RailworksForge.Core.Common;

using Serilog;

namespace RailworksForge.Core.Config;

public static partial class SteamLibraries
{
    private static readonly string GameFolder = Path.Join("steamapps", "common", "RailWorks");

    public static IEnumerable<string> GetGameDirectoryCandidates()
    {
        return GetSteamDirectories()
            .Where(directory => !string.IsNullOrWhiteSpace(directory))
            .SelectMany(GetLibraries)
            .Select(library => Path.Join(library, GameFolder));
    }

    // Steam keeps its own folder as a library even when libraryfolders.vdf is missing or can't be read.
    internal static List<string> GetLibraries(string steamDirectory)
    {
        var libraryFile = Path.Join(steamDirectory, "steamapps", "libraryfolders.vdf");

        try
        {
            var content = File.Exists(libraryFile) ? File.ReadAllText(libraryFile) : string.Empty;

            return [steamDirectory, ..ReadLibraryPaths(content)];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Warning(exception, "Could not read the Steam libraries at {Path}", libraryFile);

            return [steamDirectory];
        }
    }

    internal static List<string> ReadLibraryPaths(string content)
    {
        return LibraryPath()
            .Matches(content)
            .Select(match => match.Groups["path"].Value.Replace(@"\\", @"\"))
            .ToList();
    }

    private static List<string> GetSteamDirectories()
    {
        if (OperatingSystem.IsWindows())
        {
            return GetWindowsSteamDirectories();
        }

        var home = Paths.GetHomeDirectory();

        return [Path.Join(home, ".steam", "steam"), Path.Join(home, ".local", "share", "Steam")];
    }

    [SupportedOSPlatform("windows")]
    private static List<string> GetWindowsSteamDirectories()
    {
        var userPath = ReadRegistryPath(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath");
        var machinePath = ReadRegistryPath(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");

        return new[] { machinePath, userPath }.OfType<string>().ToList();
    }

    // Registry access can be refused by policy, which must not stop the app from starting.
    [SupportedOSPlatform("windows")]
    internal static string? ReadRegistryPath(string key, string valueName)
    {
        try
        {
            return Registry.GetValue(key, valueName, null) as string;
        }
        catch (Exception exception)
        {
            Log.Warning(exception, "Could not read {Value} from {Key}", valueName, key);

            return null;
        }
    }

    [GeneratedRegex("""
        "path"\s+"(?<path>[^"]+)"
        """, RegexOptions.IgnoreCase)]
    private static partial Regex LibraryPath();
}
