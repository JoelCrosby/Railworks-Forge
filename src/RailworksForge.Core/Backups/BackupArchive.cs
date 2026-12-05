namespace RailworksForge.Core.Backups;

public sealed record BackupArchive
{
    public required string Path { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required BackupReason Reason { get; init; }

    public required IReadOnlyList<string> Files { get; init; }

    public required long Size { get; init; }
}
