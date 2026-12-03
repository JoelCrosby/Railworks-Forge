namespace RailworksForge.Core.Diagnostics;

public sealed record CrashReport
{
    public required string Summary { get; init; }

    public required string Text { get; init; }

    public string? FilePath { get; init; }
}
