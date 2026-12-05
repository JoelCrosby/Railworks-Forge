using System.Collections.Generic;

using RailworksForge.Core.Backups;

namespace RailworksForge.ViewModels;

public sealed record BackupTarget
{
    public required string Name { get; init; }

    public required string BackupDirectory { get; init; }

    public required IReadOnlyList<BackupArchive> Backups { get; init; }
}
