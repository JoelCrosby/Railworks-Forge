using RailworksForge.Core.Common;
using RailworksForge.Core.Config;

namespace RailworksForge.Core.Tests;

// The game directory is process-wide, so these tests can't run beside others that read it.
[CollectionDefinition(nameof(GameDirectoryServiceTests), DisableParallelization = true)]
public class GameDirectoryServiceCollection;

[Collection(nameof(GameDirectoryServiceTests))]
public class GameDirectoryServiceTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("railworks-directory-");
    private readonly FakeSettings _settings = new();
    private readonly GameDirectoryService _service;
    private int _appliedCount;

    public GameDirectoryServiceTests()
    {
        Paths.OverrideGameDirectory(string.Empty);

        _service = new GameDirectoryService(_settings);
        _service.Applied += () => _appliedCount++;
    }

    public void Dispose()
    {
        Paths.OverrideGameDirectory(string.Empty);
        _root.Delete(recursive: true);
    }

    [Fact]
    public void Change_ToTheFirstDirectory_AppliesItStraightAway()
    {
        var game = CreateGame("First");

        Assert.Equal(GameDirectoryChange.Applied, _service.Change(game));
        Assert.Equal(game, _service.Current);
        Assert.Equal(game, _settings.Current.GameDirectoryPath);
        Assert.Equal(1, _appliedCount);
    }

    [Fact]
    public void Change_WhenSavingFails_StillAppliesTheFirstDirectoryAndReportsTheFailure()
    {
        var game = CreateGame("First");
        _settings.FailsToSave = true;

        Assert.Throws<IOException>(() => _service.Change(game));
        Assert.Equal(game, _service.Current);
        Assert.Equal(1, _appliedCount);
    }

    [Fact]
    public void Change_AfterTheDirectoryInUseDisappears_NeedsARestart()
    {
        var first = CreateGame("First");
        _service.Change(first);
        Directory.Delete(first, recursive: true);

        Assert.Equal(GameDirectoryChange.RestartRequired, _service.Change(CreateGame("Second")));
        Assert.Equal(first, _service.Current);
        Assert.Equal(1, _appliedCount);
    }

    [Fact]
    public void Change_ToTheDirectoryInUse_OnlySavesIt()
    {
        var game = CreateGame("First");
        _service.Change(game);

        Assert.Equal(GameDirectoryChange.Saved, _service.Change(game + Path.DirectorySeparatorChar));
    }

    private string CreateGame(string name)
    {
        var game = Path.Join(_root.FullName, name);

        Directory.CreateDirectory(Path.Join(game, "Assets"));
        Directory.CreateDirectory(Path.Join(game, "Content"));

        return game;
    }

    private sealed class FakeSettings : ISettingsService
    {
        public bool FailsToSave { get; set; }

        public ConfigurationOptions Current { get; private set; } = new();

        public void Update(Func<ConfigurationOptions, ConfigurationOptions> change)
        {
            Current = change(Current);

            if (FailsToSave)
            {
                throw new IOException("locked");
            }
        }
    }
}
