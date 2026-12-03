using RailworksForge.Core.Common;
using RailworksForge.Core.Config;

namespace RailworksForge.Core.Tests;

public class GameDirectoryTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("railworks-game-");
    private readonly string _game;

    public GameDirectoryTests()
    {
        _game = Path.Join(_root.FullName, "steamapps", "common", "RailWorks");

        Directory.CreateDirectory(Path.Join(_game, "Assets"));
        Directory.CreateDirectory(Path.Join(_game, "Content"));
    }

    public void Dispose()
    {
        _root.Delete(recursive: true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("steamapps")]
    [InlineData("steamapps/common")]
    [InlineData("steamapps/common/RailWorks")]
    [InlineData("steamapps/common/RailWorks/Assets")]
    [InlineData("steamapps/common/RailWorks/Content")]
    public void LocateGameDirectory_FindsTheGameFromNearbyFolders(string selected)
    {
        var located = Paths.LocateGameDirectory(Path.Join(_root.FullName, selected));

        Assert.NotNull(located);
        Assert.Equal(Path.GetFullPath(_game), Path.GetFullPath(located));
    }

    [Fact]
    public void LocateGameDirectory_WithoutAGameNearby_FindsNothing()
    {
        var unrelated = Directory.CreateDirectory(Path.Join(_root.FullName, "Downloads", "Files"));

        Assert.Null(Paths.LocateGameDirectory(unrelated.FullName));
    }

    [Fact]
    public void ReadLibraryPaths_ReadsEveryLibraryAndUnescapesIt()
    {
        const string content = """
            "libraryfolders"
            {
                "0"
                {
                    "path"		"C:\\Program Files (x86)\\Steam"
                    "apps" { "228980" "1" }
                }
                "1"
                {
                    "path"		"D:\\SteamLibrary"
                    "apps" { "24010" "1" }
                }
            }
            """;

        Assert.Equal([@"C:\Program Files (x86)\Steam", @"D:\SteamLibrary"], SteamLibraries.ReadLibraryPaths(content));
    }

    [Fact]
    public void GetLibraries_WithoutALibraryFile_StillChecksTheSteamFolder()
    {
        Assert.Equal([_root.FullName], SteamLibraries.GetLibraries(_root.FullName));
    }

    [Fact]
    public void MoveIntoPlace_ReplacesAReadOnlyFile()
    {
        var source = Path.Join(_root.FullName, "staged.bin");
        var destination = Path.Join(_root.FullName, "Scenario.bin");

        File.WriteAllText(source, "edited");
        File.WriteAllText(destination, "original");
        File.SetAttributes(destination, FileAttributes.ReadOnly);

        Paths.MoveIntoPlace(source, destination);

        Assert.Equal("edited", File.ReadAllText(destination));
        Assert.False(new FileInfo(destination).IsReadOnly);
    }
}
