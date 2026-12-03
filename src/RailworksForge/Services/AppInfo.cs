using System.Reflection;

namespace RailworksForge.Services;

public static class AppInfo
{
    public const string SourceCodeUri = "https://github.com/JoelCrosby/Railworks-Forge";

    public static string Version { get; } = GetVersion();

    // The informational version carries the build's commit after a '+', which isn't useful to show.
    private static string GetVersion()
    {
        var assembly = typeof(AppInfo).Assembly;
        var informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        var version = informationalVersion ?? assembly.GetName().Version?.ToString() ?? string.Empty;
        var metadataStart = version.IndexOf('+');

        return metadataStart < 0 ? version : version[..metadataStart];
    }
}
