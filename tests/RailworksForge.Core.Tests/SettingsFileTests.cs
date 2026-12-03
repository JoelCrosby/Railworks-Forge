using System.Text.Json;

using RailworksForge.Core.Config;

namespace RailworksForge.Core.Tests;

public class SettingsFileTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("railworks-settings-");
    private readonly string _path;

    public SettingsFileTests()
    {
        _path = Path.Join(_root.FullName, "settings.json");
    }

    public void Dispose()
    {
        _root.Delete(recursive: true);
    }

    [Fact]
    public void Set_WhileTheFileIsLocked_KeepsItAndReadsItOnceItIsReleased()
    {
        var saved = new ConfigurationOptions { GameDirectoryPath = "/games/RailWorks", Theme = "Dark" };
        File.WriteAllText(_path, JsonSerializer.Serialize(saved, Configuration.JsonContext.ConfigurationOptions));
        var settings = new SettingsFile(_path);

        using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Empty(settings.Get().GameDirectoryPath);
            Assert.Throws<IOException>(() => settings.Set(settings.Get() with { Theme = "Light" }));
            Assert.Equal("Light", settings.Get().Theme);
        }

        Assert.Equal("/games/RailWorks", settings.Get().GameDirectoryPath);
        Assert.Equal("Dark", settings.Get().Theme);

        settings.Set(settings.Get() with { Theme = "Light" });

        var reopened = new SettingsFile(_path).Get();

        Assert.Equal("/games/RailWorks", reopened.GameDirectoryPath);
        Assert.Equal("Light", reopened.Theme);
    }

    [Fact]
    public void Get_WhenTheFolderCannotBeCreated_UsesDefaults()
    {
        var blocker = Path.Join(_root.FullName, "blocker");
        File.WriteAllText(blocker, string.Empty);
        var settings = new SettingsFile(Path.Join(blocker, "settings.json"));

        Assert.Equal("System", settings.Get().Theme);
        Assert.ThrowsAny<Exception>(() => settings.Set(settings.Get() with { Theme = "Dark" }));
        Assert.Equal("Dark", settings.Get().Theme);
    }
}
