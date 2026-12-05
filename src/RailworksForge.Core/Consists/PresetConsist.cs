namespace RailworksForge.Core.Consists;

public sealed record PresetConsist
{
    public required SavedConsist Preset { get; init; }

    public PreloadConsist? Consist { get; init; }

    public int MissingVehicles { get; init; }
}
