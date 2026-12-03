namespace RailworksForge.Core.Exceptions;

public class SerzNotFoundException(string path) : Exception($"The game's file converter was not found at {path}.")
{
    public string Path { get; } = path;
}
