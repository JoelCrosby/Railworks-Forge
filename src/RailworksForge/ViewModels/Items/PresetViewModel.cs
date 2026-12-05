using RailworksForge.Core.Consists;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public sealed class PresetViewModel(PresetConsist preset)
{
    public PresetConsist Preset { get; } = preset;

    public string Name => Preset.Preset.Name;

    public string LocomotiveName => Preset.Preset.LocomotiveName;

    public bool IsReadable => Preset.Consist is not null;

    public bool HasMissingVehicles => Preset.MissingVehicles > 0;

    public bool CanApply => IsReadable && !HasMissingVehicles;

    public bool HasProblem => !CanApply;

    public string DetailsText { get; } = FormatDetails(preset);

    public string ProblemText { get; } = FormatProblem(preset);

    private static string FormatDetails(PresetConsist preset)
    {
        var vehicleCount = preset.Consist?.ConsistEntries.Count ?? 0;

        return string.Format(Strings.preset_vehicle_count.CurrentValue, vehicleCount);
    }

    private static string FormatProblem(PresetConsist preset)
    {
        if (preset.Consist is null)
        {
            return Strings.preset_unreadable.CurrentValue;
        }

        return string.Format(Strings.preset_missing_vehicles.CurrentValue, preset.MissingVehicles);
    }
}
