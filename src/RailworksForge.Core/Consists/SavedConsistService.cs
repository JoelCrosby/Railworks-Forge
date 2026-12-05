using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Config;
using RailworksForge.Core.Scenarios;

using Serilog;

namespace RailworksForge.Core.Consists;

public class SavedConsistService : ISavedConsistService
{
    private const string ConsistsFilename = "consists";

    // Saves the consist as it stands in the editor, including edits that have not been applied yet.
    public async Task Save(IScenarioEditor editor, Consist consist, string name, CancellationToken cancellationToken)
    {
        var session = await editor.GetSession(cancellationToken);
        var consistElement = await session.GetConsistRailVehiclesXml(consist);
        var savedConsist = new SavedConsist
        {
            Name = name,
            LocomotiveName = consist.LocomotiveName,
            ConsistElement = consistElement,
        };
        var savedConsists = GetSavedConsists();

        savedConsists.Add(savedConsist);

        Configuration.SaveConfig(ConsistsFilename, savedConsists, Configuration.JsonContext.ListSavedConsist);
    }

    public List<SavedConsist> GetSavedConsists()
    {
        return Configuration.GetConfigFromPath(ConsistsFilename, [], Configuration.JsonContext.ListSavedConsist);
    }

    // Installed content may have changed since the presets were last listed, so nothing is taken from earlier checks.
    public async Task<List<PresetConsist>> GetPresets(CancellationToken cancellationToken)
    {
        Cache.ClearAcquisitionStates();

        var presets = new List<PresetConsist>();

        foreach (var preset in GetSavedConsists())
        {
            presets.Add(await ReadPreset(preset, cancellationToken));
        }

        return presets;
    }

    private static async Task<PresetConsist> ReadPreset(SavedConsist preset, CancellationToken cancellationToken)
    {
        try
        {
            var consist = await SavedConsistReader.Read(preset, cancellationToken);
            var missingVehicles = consist.ConsistEntries.Count(IsMissing);

            return new PresetConsist
            {
                Preset = preset,
                Consist = consist,
                MissingVehicles = missingVehicles,
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.Warning(exception, "Could not read the preset {Preset}", preset.Name);

            return new PresetConsist { Preset = preset };
        }
    }

    private static bool IsMissing(ConsistEntry entry)
    {
        var isBlueprintMissing = entry.Blueprint.AcquisitionState is not AcquisitionState.Found;
        var isReskinMissing = entry.Reskin is {} reskin && reskin.AcquisitionState is not AcquisitionState.Found;

        return isBlueprintMissing || isReskinMissing;
    }

    public void Delete(SavedConsist preset)
    {
        var savedConsists = GetSavedConsists();
        var index = savedConsists.IndexOf(preset);

        if (index < 0)
        {
            return;
        }

        savedConsists.RemoveAt(index);

        Configuration.SaveConfig(ConsistsFilename, savedConsists, Configuration.JsonContext.ListSavedConsist);
    }
}
