namespace RailworksForge.Core.Packaging;

public sealed record PackagePreview
{
    public required string PackagePath { get; init; }

    public required string Name { get; init; }

    public required string Author { get; init; }

    public required bool IsAlreadyInstalled { get; init; }

    public required int FileCount { get; init; }

    // Relative to the game folder.
    public required IReadOnlyList<string> ReplacedFiles { get; init; }

    public required long ReplacedSize { get; init; }
}
