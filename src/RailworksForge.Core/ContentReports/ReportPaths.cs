using RailworksForge.Core.Common;

namespace RailworksForge.Core.ContentReports;

// Reports are made to be shared, so file paths in them, error messages included, never show where the game or the
// app's cache is installed, or the user's name in a home folder path.
internal static class ReportPaths
{
    public static string Anonymise(string text)
    {
        var anonymised = RemovePrefix(text, Paths.GetGameDirectory(), string.Empty);

        anonymised = RemovePrefix(anonymised, Paths.GetCacheFolder(), string.Empty);

        return RemovePrefix(anonymised, Paths.GetHomeDirectory(), "~");
    }

    private static string RemovePrefix(string text, string directory, string replacement)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(directory);

        if (trimmed.Length is 0)
        {
            return text;
        }

        return text.Replace(trimmed, replacement, StringComparison.OrdinalIgnoreCase);
    }
}
