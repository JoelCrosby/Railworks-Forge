using RailworksForge.Core.Common;
using RailworksForge.Core.Diagnostics;

namespace RailworksForge.Core.Tests;

public class CrashReportsTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("railworks-crash-");

    public void Dispose()
    {
        _root.Delete(recursive: true);
    }

    [Fact]
    public void Create_IncludesTheErrorAndVersionWithoutTheUsersFolder()
    {
        var path = Path.Join(Paths.GetHomeDirectory(), "RailWorks", "Scenario.bin");
        var exception = new Exception("outer failure", new IOException($"Could not read {path}"));

        var report = CrashReports.Create(exception, "1.2.3");

        Assert.StartsWith("IOException: Could not read ~", report.Summary);
        Assert.Contains("Railworks Forge: 1.2.3", report.Text);
        Assert.Contains("outer failure", report.Text);
        Assert.DoesNotContain(path, report.Text);
    }

    [Theory]
    [InlineData(@"Open C:\Users\Sam\file", "Open ~\\file")]
    [InlineData(@"Open c:\users\sam\file", "Open ~\\file")]
    [InlineData(@"""C:\\Users\\Sam\\file""", @"""~\\file""")]
    [InlineData("file:///C:/Users/Sam/file", "file:///~/file")]
    public void Redact_ReplacesEverySpellingOfTheUsersFolder(string text, string expected)
    {
        Assert.Equal(expected, CrashReports.Redact(text, @"C:\Users\Sam"));
    }

    [Fact]
    public void ReadRecentLog_KeepsOnlyTheLastLinesOfAnOpenLog()
    {
        var path = Path.Join(_root.FullName, "railworks-forge-20260101.log");

        using var writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read));

        for (var line = 1; line <= 200; line++)
        {
            writer.WriteLine($"line {line}");
        }

        writer.Flush();

        var lines = CrashReports.ReadRecentLog(_root.FullName).Split(Environment.NewLine);

        Assert.Equal(80, lines.Length);
        Assert.Equal("line 200", lines[^1]);
    }

    [Fact]
    public void ReadRecentLog_WithoutALogFolder_IsEmpty()
    {
        Assert.Empty(CrashReports.ReadRecentLog(Path.Join(_root.FullName, "missing")));
    }

    [Fact]
    public void Save_FallsBackToTheNextFolderAndKeepsOnlyTheNewestReports()
    {
        var blocker = Path.Join(_root.FullName, "blocker");
        var directory = Path.Join(_root.FullName, "crashes");
        var report = new CrashReport { Summary = "IOException: broken", Text = "IOException: broken\nDetails" };
        File.WriteAllText(blocker, string.Empty);
        Directory.CreateDirectory(directory);

        for (var day = 10; day < 22; day++)
        {
            File.WriteAllText(Path.Join(directory, $"crash-200001{day}-000000-000.txt"), string.Empty);
        }

        var saved = CrashReports.Save(report, [Path.Join(blocker, "crashes"), directory]);

        Assert.Equal(10, Directory.GetFiles(directory).Length);
        Assert.Equal(saved, CrashReports.Load(saved.FilePath!));
    }

    [Fact]
    public void Load_OfAMissingReport_FindsNothing()
    {
        Assert.Null(CrashReports.Load(Path.Join(_root.FullName, "crash.txt")));
    }
}
