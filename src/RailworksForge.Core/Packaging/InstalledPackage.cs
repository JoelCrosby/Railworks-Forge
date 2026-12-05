namespace RailworksForge.Core.Packaging;

public sealed record InstalledPackage
{
    public required string Name { get; init; }

    public required string Author { get; init; }

    // Relative to the game folder, as the package record lists them.
    public required IReadOnlyList<string> Files { get; init; }

    public required bool HasInstallBackup { get; init; }
}
