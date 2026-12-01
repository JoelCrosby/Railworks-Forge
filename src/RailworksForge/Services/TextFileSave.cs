namespace RailworksForge.Services;

public sealed record TextFileSave
{
    public required string Title { get; init; }

    public required string SuggestedFileName { get; init; }

    public required FileTypeFilter FileType { get; init; }

    public required string Contents { get; init; }

    public bool IncludeByteOrderMark { get; init; }
}
