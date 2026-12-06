using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;

namespace RailworksForge.Core.Tests;

[Collection(nameof(GameDirectoryServiceTests))]
public sealed class StringExtensionsTests : IDisposable
{
    private readonly string _game = Path.Join(Path.GetTempPath(), "railworks-game");

    public StringExtensionsTests()
    {
        Paths.OverrideGameDirectory(_game);
    }

    public void Dispose()
    {
        Paths.OverrideGameDirectory(string.Empty);
    }

    [Fact]
    public void ToRelativeGamePath_RemovesTheGameFolder()
    {
        var path = Path.Join(_game, "Assets", "Kuju", "Pack.ap");

        Assert.Equal(Path.Join("Assets", "Kuju", "Pack.ap"), path.ToRelativeGamePath().TrimStart(Path.DirectorySeparatorChar));
    }

    [Theory]
    [InlineData("short")]
    [InlineData("/elsewhere/entirely/a/longer/path/than/the/game/folder.bin")]
    public void ToRelativeGamePath_LeavesAPathOutsideTheGameFolderAsItIs(string path)
    {
        Assert.Equal(path, path.ToRelativeGamePath());
    }
}
