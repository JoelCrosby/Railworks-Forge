namespace RailworksForge.Core.Config;

public interface IGameDirectoryService
{
    event Action? Applied;

    string Current { get; }

    bool IsCurrentValid { get; }

    bool IsValid(string? path);

    string? Locate(string path);

    void Resolve();

    GameDirectoryChange Change(string path);
}
