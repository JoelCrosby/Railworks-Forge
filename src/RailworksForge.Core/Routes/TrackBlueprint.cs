using RailworksForge.Core.Assets;

namespace RailworksForge.Core.Routes;

public record TrackBlueprint(Blueprint Blueprint)
{
    public int Count { get; private set; } = 1;

    public bool IsInstalled { get; set; } = true;

    // The blueprint's own display name, when it is installed and readable.
    public string? DisplayName { get; set; }

    public void Add()
    {
        Count++;
    }
}
