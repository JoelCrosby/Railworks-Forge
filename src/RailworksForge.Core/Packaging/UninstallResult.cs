namespace RailworksForge.Core.Packaging;

public sealed record UninstallResult
{
    public required int DeletedFiles { get; init; }

    public required int SharedFiles { get; init; }

    public required int RestoredFiles { get; init; }
}
