using RailworksForge.Core.Common;

namespace RailworksForge.Core.Extensions;

public static class StringExtensions
{
    public static string NormalisePath(this string value)
    {
        return value.Normalize().ToLowerInvariant().Replace('\\', '/');
    }

    public static string ToRelativeGamePath(this string value)
    {
        var length = Paths.GetGameDirectory().Length;
        return value[length..];
    }
}
