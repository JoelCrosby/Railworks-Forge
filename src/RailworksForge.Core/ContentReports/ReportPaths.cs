using RailworksForge.Core.Common;

namespace RailworksForge.Core.ContentReports;

// Reports are made to be shared, so file paths in them, error messages included, never show where the game or the
// app's caches are installed, or the user's name in a home folder path. Archived route files are read from the
// extraction cache in the configuration folder, so that is removed as well as the cache folder.
internal static class ReportPaths
{
    public static string Anonymise(string text)
    {
        var anonymised = RemovePrefix(text, Paths.GetGameDirectory(), string.Empty);

        anonymised = RemovePrefix(anonymised, Paths.CacheOutputPath, string.Empty);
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
