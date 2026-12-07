using RailworksForge.Core.Common;

namespace RailworksForge.Core.Tests;

public sealed class StagedFilesTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("railworks-staged-");

    public void Dispose()
    {
        foreach (var file in _directory.EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.IsReadOnly = false;
        }

        _directory.Delete(recursive: true);
    }

    [Fact]
    public void Commit_ReplacesEveryFileAndLeavesNothingBehind()
    {
        var binary = WriteFile("Scenario.bin", "old binary");
        var properties = Path.Join(_directory.FullName, "ScenarioProperties.xml");

        using (var staged = new StagedFiles())
        {
            File.WriteAllText(staged.Stage(binary), "new binary");
            File.WriteAllText(staged.Stage(properties), "new properties");

            staged.Commit();
        }

        Assert.Equal("new binary", File.ReadAllText(binary));
        Assert.Equal("new properties", File.ReadAllText(properties));
        Assert.Equal(["Scenario.bin", "ScenarioProperties.xml"], ListFiles());
    }

    [Fact]
    public void Commit_WhenALaterFileCantBeMovedIntoPlace_PutsBackTheFilesAlreadyReplaced()
    {
        var binary = WriteFile("Scenario.bin", "old binary");
        var blockedProperties = Directory.CreateDirectory(Path.Join(_directory.FullName, "ScenarioProperties.xml"));

        using (var staged = new StagedFiles())
        {
            File.WriteAllText(staged.Stage(binary), "new binary");
            File.WriteAllText(staged.Stage(blockedProperties.FullName), "new properties");

            var error = Record.Exception(staged.Commit);

            Assert.True(error is IOException or UnauthorizedAccessException, $"Expected a failed move, got {error}");
        }

        Assert.Equal("old binary", File.ReadAllText(binary));
        Assert.Equal(["Scenario.bin"], ListFiles());
    }

    [Fact]
    public void Commit_RolledBack_KeepsAReadOnlyFileReadOnly()
    {
        var binary = WriteFile("Scenario.bin", "old binary");
        var blockedProperties = Directory.CreateDirectory(Path.Join(_directory.FullName, "ScenarioProperties.xml"));
        new FileInfo(binary).IsReadOnly = true;

        using (var staged = new StagedFiles())
        {
            File.WriteAllText(staged.Stage(binary), "new binary");
            File.WriteAllText(staged.Stage(blockedProperties.FullName), "new properties");

            Assert.ThrowsAny<Exception>(staged.Commit);
        }

        Assert.Equal("old binary", File.ReadAllText(binary));
        Assert.True(new FileInfo(binary).IsReadOnly);
    }

    [Fact]
    public void StageHash_ReplacesTheHashWithTheFile()
    {
        var binary = WriteFile("Scenario.bin", "old binary");
        WriteFile("Scenario.bin.MD5", "stale");

        using (var staged = new StagedFiles())
        {
            File.WriteAllText(staged.Stage(binary), "new binary");
            staged.StageHash(binary);
            staged.Commit();
        }

        var expected = System.Security.Cryptography.MD5.HashData("new binary"u8.ToArray());

        Assert.Equal(expected, File.ReadAllBytes(Path.Join(_directory.FullName, "Scenario.bin.MD5")));
        Assert.Equal(["Scenario.bin", "Scenario.bin.MD5"], ListFiles());
    }

    [Fact]
    public void Commit_WhenAFileWasNotWritten_ReplacesNothing()
    {
        var binary = WriteFile("Scenario.bin", "old binary");
        var properties = WriteFile("ScenarioProperties.xml", "old properties");

        using (var staged = new StagedFiles())
        {
            File.WriteAllText(staged.Stage(binary), "new binary");
            staged.Stage(properties);

            Assert.Throws<FileNotFoundException>(staged.Commit);
        }

        Assert.Equal("old binary", File.ReadAllText(binary));
        Assert.Equal("old properties", File.ReadAllText(properties));
        Assert.Equal(["Scenario.bin", "ScenarioProperties.xml"], ListFiles());
    }

    [Fact]
    public void Disposed_WithoutCommitting_RemovesTheStagedFiles()
    {
        var binary = WriteFile("Scenario.bin", "old binary");

        using (var staged = new StagedFiles())
        {
            File.WriteAllText(staged.Stage(binary), "new binary");
        }

        Assert.Equal("old binary", File.ReadAllText(binary));
        Assert.Equal(["Scenario.bin"], ListFiles());
    }

    [Fact]
    public void StageCopy_ReplacesAReadOnlyFileFromAnotherFolder()
    {
        var source = Directory.CreateTempSubdirectory("railworks-converted-");

        try
        {
            var converted = Path.Join(source.FullName, "Tracks.bin");
            var tracks = WriteFile("Tracks.bin", "old tracks");
            File.WriteAllText(converted, "new tracks");
            new FileInfo(tracks).IsReadOnly = true;

            using (var staged = new StagedFiles())
            {
                staged.StageCopy(converted, tracks);
                staged.Commit();
            }

            Assert.Equal("new tracks", File.ReadAllText(tracks));
            Assert.True(File.Exists(converted));
            Assert.Equal(["Tracks.bin"], ListFiles());
        }
        finally
        {
            source.Delete(recursive: true);
        }
    }

    private string WriteFile(string name, string content)
    {
        var path = Path.Join(_directory.FullName, name);

        File.WriteAllText(path, content);

        return path;
    }

    private List<string> ListFiles()
    {
        return Directory
            .EnumerateFiles(_directory.FullName)
            .Select(path => Path.GetFileName(path)!)
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
