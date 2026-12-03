using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

using RailworksForge.Core.Common;

namespace RailworksForge.Core.Diagnostics;

// Runs while the app is failing, so nothing here may depend on settings, logging or the game folder working.
public static class CrashReports
{
    private const int MaxLogLines = 80;
    private const int MaxKeptReports = 10;
    private const string FilePattern = "crash-*.txt";

    public static CrashReport Create(Exception exception, string appVersion)
    {
        var cause = exception.GetBaseException();
        var summary = $"{cause.GetType().Name}: {cause.Message}".ReplaceLineEndings(" ");
        var text = new StringBuilder()
            .AppendLine(Redact(summary))
            .AppendLine()
            .AppendLine(CultureInfo.InvariantCulture, $"Railworks Forge: {appVersion}")
            .AppendLine(CultureInfo.InvariantCulture, $"System: {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})")
            .AppendLine(CultureInfo.InvariantCulture, $"Runtime: {RuntimeInformation.FrameworkDescription}")
            .AppendLine(CultureInfo.InvariantCulture, $"Language: {CultureInfo.CurrentCulture.Name}")
            .AppendLine(CultureInfo.InvariantCulture, $"Time: {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss} UTC")
            .AppendLine()
            .AppendLine(Redact(exception.ToString()))
            .AppendLine()
            .AppendLine("Recent log:")
            .AppendLine(Redact(ReadRecentLog(Paths.GetLoggingPath())))
            .ToString();

        return new CrashReport { Summary = Redact(summary), Text = text };
    }

    public static CrashReport Save(CrashReport report)
    {
        return Save(report, [
            Path.Join(Paths.GetConfigurationFolder(), "crashes"),
            Path.Join(Path.GetTempPath(), nameof(RailworksForge), "crashes"),
        ]);
    }

    internal static CrashReport Save(CrashReport report, string[] directories)
    {
        var path = directories.Select(directory => TryWrite(directory, report.Text)).FirstOrDefault(written => written is not null);

        return report with { FilePath = path };
    }

    public static CrashReport? Load(string path)
    {
        try
        {
            var text = File.ReadAllText(path);
            var summary = text.Split('\n', 2)[0].Trim();

            return new CrashReport { Summary = summary, Text = text, FilePath = path };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Reports are shared publicly, and the user's folder usually holds their name.
    internal static string Redact(string text)
    {
        return Redact(text, Paths.GetHomeDirectory());
    }

    internal static string Redact(string text, string homeDirectory)
    {
        var hasNothingToRedact = homeDirectory.Length <= 1;

        if (hasNothingToRedact)
        {
            return text;
        }

        return text
            .Replace(homeDirectory, "~", StringComparison.OrdinalIgnoreCase)
            .Replace(homeDirectory.Replace(@"\", @"\\"), "~", StringComparison.OrdinalIgnoreCase)
            .Replace(homeDirectory.Replace('\\', '/'), "~", StringComparison.OrdinalIgnoreCase);
    }

    internal static string ReadRecentLog(string logDirectory)
    {
        try
        {
            var latest = new DirectoryInfo(logDirectory)
                .EnumerateFiles("railworks-forge-*.log")
                .MaxBy(file => file.LastWriteTimeUtc);

            if (latest is null)
            {
                return string.Empty;
            }

            // The log may still be open for writing.
            using var stream = new FileStream(latest.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            var recent = new Queue<string>();

            while (reader.ReadLine() is {} line)
            {
                recent.Enqueue(line);

                if (recent.Count > MaxLogLines)
                {
                    recent.Dequeue();
                }
            }

            return string.Join(Environment.NewLine, recent);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return string.Empty;
        }
    }

    private static string? TryWrite(string directory, string text)
    {
        try
        {
            Directory.CreateDirectory(directory);

            var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            var path = Path.Join(directory, $"crash-{timestamp}.txt");

            File.WriteAllText(path, text);
            DeleteOldReports(directory);

            return path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void DeleteOldReports(string directory)
    {
        var oldReports = Directory.GetFiles(directory, FilePattern).OrderDescending().Skip(MaxKeptReports);

        foreach (var path in oldReports)
        {
            File.Delete(path);
        }
    }
}
