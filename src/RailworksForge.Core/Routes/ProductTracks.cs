namespace RailworksForge.Core.Routes;

// A product's track blueprints, and how many of its track blueprints could not be read and are left out.
public record ProductTracks(List<Track> Tracks, int UnreadableCount)
{
    public static readonly ProductTracks Empty = new([], 0);
}
