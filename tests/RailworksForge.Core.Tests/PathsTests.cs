using RailworksForge.Core.Common;

namespace RailworksForge.Core.Tests;

public class PathsTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("railworks-paths-");

    public PathsTests()
    {
        var product = Directory.CreateDirectory(Path.Join(_root.FullName, "Assets", "Kuju", "RailSimulator"));
        File.WriteAllText(Path.Join(product.FullName, "Blueprint.bin"), string.Empty);
    }

    public void Dispose()
    {
        _root.Delete(recursive: true);
    }

    [Theory]
    [InlineData("Assets/Kuju/RailSimulator/Blueprint.bin")]
    [InlineData("assets/KUJU/railsimulator/blueprint.BIN")]
    [InlineData(@"Assets\kuju\RailSimulator\Blueprint.bin")]
    public void GetActualPathFromInsensitive_ResolvesAnyCase(string relativePath)
    {
        var expected = Path.Join(_root.FullName, "Assets", "Kuju", "RailSimulator", "Blueprint.bin");

        var withRoot = Paths.GetActualPathFromInsensitive(Path.Join(_root.FullName, relativePath), _root.FullName);
        var withoutRoot = Paths.GetActualPathFromInsensitive(Path.Join(_root.FullName, relativePath));

        Assert.Equal(expected, withRoot);
        Assert.Equal(expected, withoutRoot);
    }

    [Fact]
    public void GetActualPathFromInsensitive_ReturnsNullForMissingPath()
    {
        var missing = Path.Join(_root.FullName, "assets", "kuju", "Missing", "Blueprint.bin");

        Assert.Null(Paths.GetActualPathFromInsensitive(missing, _root.FullName));
    }

    [Theory]
    [InlineData("Assets/Kuju/RailSimulator/Blueprint.bin", true)]
    [InlineData("assets/KUJU/railsimulator/blueprint.BIN", true)]
    [InlineData(@"Assets\kuju\RailSimulator", true)]
    [InlineData("assets/kuju/Missing/Blueprint.bin", false)]
    public void Exists_IgnoresCase(string relativePath, bool expected)
    {
        var path = Path.Join(_root.FullName, relativePath);

        Assert.Equal(expected, Paths.Exists(path, _root.FullName));
    }

    [Fact]
    public void GetActualPathFromInsensitive_IgnoresRootThatIsNotAPrefix()
    {
        var path = Path.Join(_root.FullName, "assets", "kuju", "railsimulator", "blueprint.bin");
        var unrelatedRoot = Path.Join(_root.FullName, "Assets", "Other");
        var expected = Path.Join(_root.FullName, "Assets", "Kuju", "RailSimulator", "Blueprint.bin");

        Assert.Equal(expected, Paths.GetActualPathFromInsensitive(path, unrelatedRoot));
    }

    [Fact]
    public void GetAssetCachePath_PutsTheOutputOfACachedFileBesideIt()
    {
        // Such as a route's Tracks.bin extracted from its archive into the cache before it is converted.
        var folder = Path.Join(Paths.CacheOutputPath, "Content", "Routes", _root.Name);
        var cached = Path.Join(folder, "Networks", "Tracks.bin");

        try
        {
            Assert.Equal(cached + ".xml", Paths.GetAssetCachePath(cached, isBin: true));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void GetWritePath_KeepsTheCasingOfFoldersAlreadyOnDisk()
    {
        Directory.CreateDirectory(Path.Join(_root.FullName, "route", "networks"));

        var writePath = Paths.GetWritePath(Path.Join(_root.FullName, "Route", "Networks", "Tracks.bin"));

        File.WriteAllText(writePath, string.Empty);

        var routeFolders = Directory.GetDirectories(_root.FullName, "route", new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive });
        var networkFolders = Directory.GetDirectories(routeFolders.Single());

        Assert.Single(networkFolders);
        Assert.True(File.Exists(Path.Join(networkFolders[0], "Tracks.bin")));
    }

    [Fact]
    public void GetWritePath_ReplacesAnExistingFileWithDifferentCasing()
    {
        var existing = Path.Join(_root.FullName, "Assets", "Kuju", "RailSimulator", "Blueprint.bin");

        var writePath = Paths.GetWritePath(Path.Join(_root.FullName, "assets", "kuju", "railsimulator", "blueprint.bin"));

        Assert.Equal(existing, writePath, ignoreCase: !OperatingSystem.IsLinux());
    }

    [Fact]
    public void GetAssetCachePath_OnlyChangesTheFileExtension()
    {
        var folder = Path.Join(Paths.CacheOutputPath, "Content", "Routes", _root.Name + ".binaries");
        var cached = Path.Join(folder, "Networks", "Tracks.BIN");

        try
        {
            Assert.Equal(cached + ".xml", Paths.GetAssetCachePath(cached, isBin: true));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void EnumerateArchives_MatchesTheExtensionIgnoringCase()
    {
        File.WriteAllText(Path.Join(_root.FullName, "MainContent.AP"), string.Empty);
        File.WriteAllText(Path.Join(_root.FullName, "Other.ap"), string.Empty);

        var archives = Paths.EnumerateArchives(_root.FullName).Select(Path.GetFileName).Order();

        Assert.Equal(["MainContent.AP", "Other.ap"], archives);
    }
}
