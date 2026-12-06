using RailworksForge.Core.Common;

namespace RailworksForge.Core.Extensions;

public static class StringExtensions
{
    public static string NormalisePath(this string value)
    {
        return value.Normalize().ToLowerInvariant().Replace('\\', '/');
    }

    // For logs: a path under the game folder without that folder, and any other path as it is.
    public static string ToRelativeGamePath(this string value)
    {
        var gameDirectory = Paths.GetGameDirectory();
        var isInGame = gameDirectory.Length > 0
            && value.StartsWith(gameDirectory, StringComparison.OrdinalIgnoreCase);

        return isInGame ? value[gameDirectory.Length..] : value;
    }
}
