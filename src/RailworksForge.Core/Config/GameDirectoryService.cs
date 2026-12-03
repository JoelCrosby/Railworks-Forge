using RailworksForge.Core.Common;

namespace RailworksForge.Core.Config;

public enum GameDirectoryChange
{
    Invalid,
    Saved,
    Applied,
    RestartRequired,
}

// Services read the directory for the whole session, so replacing a valid one only takes effect after a restart.
// The first valid one of a session is used straight away, since nothing has been read from the game yet.
public class GameDirectoryService(ISettingsService settings) : IGameDirectoryService
{
    private bool _hasUsedDirectory;

    public event Action? Applied;

    public string Current => Paths.GetGameDirectory();

    public bool IsCurrentValid => IsValid(Current);

    public bool IsValid(string? path)
    {
        return Paths.IsValidGameDirectory(path);
    }

    public string? Locate(string path)
    {
        return Paths.LocateGameDirectory(path);
    }

    public void Resolve()
    {
        Paths.SetGameDirectory(settings.Current.GameDirectoryPath);
        _hasUsedDirectory = _hasUsedDirectory || IsCurrentValid;
    }

    public GameDirectoryChange Change(string path)
    {
        if (!IsValid(path))
        {
            return GameDirectoryChange.Invalid;
        }

        var isFirstDirectory = !_hasUsedDirectory;

        try
        {
            settings.Update(config => config with { GameDirectoryPath = path });
        }
        finally
        {
            // Applied even when saving fails, so the app can be used while the failure is shown.
            if (isFirstDirectory)
            {
                Resolve();
                Applied?.Invoke();
            }
        }

        if (isFirstDirectory)
        {
            return GameDirectoryChange.Applied;
        }

        return IsSamePath(path, Current) ? GameDirectoryChange.Saved : GameDirectoryChange.RestartRequired;
    }

    private static bool IsSamePath(string first, string second)
    {
        var normalisedFirst = Path.TrimEndingDirectorySeparator(Path.GetFullPath(first));
        var normalisedSecond = Path.TrimEndingDirectorySeparator(Path.GetFullPath(second));

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        return string.Equals(normalisedFirst, normalisedSecond, comparison);
    }
}
