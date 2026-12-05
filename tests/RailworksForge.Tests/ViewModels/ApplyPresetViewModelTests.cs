using NSubstitute;

using RailworksForge.Core.Consists;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class ApplyPresetViewModelTests
{
    private readonly ISavedConsistService _savedConsists = Substitute.For<ISavedConsistService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly ApplyPresetViewModel _dialog;

    public ApplyPresetViewModelTests()
    {
        _dialog = new ApplyPresetViewModel(_savedConsists, _dialogs);
    }

    [Fact]
    public async Task Activate_ListsPresetsAndSelectsTheFirstThatCanBeApplied()
    {
        var missing = Preset("Night Riviera", missingVehicles: 2);
        var unreadable = Preset("Broken") with { Consist = null };
        var ready = Preset("Riviera Express");
        GivenPresets(missing, unreadable, ready);

        await _dialog.Activate();

        Assert.Equal(["Night Riviera", "Broken", "Riviera Express"], _dialog.Presets.Select(row => row.Name));
        Assert.Same(ready, _dialog.SelectedPreset?.Preset);
        Assert.True(_dialog.HasPresets);
        Assert.False(_dialog.HasNoPresets);
    }

    [Fact]
    public async Task Rows_ExplainWhyAPresetCannotBeApplied()
    {
        GivenPresets(Preset("Night Riviera", missingVehicles: 2), Preset("Broken") with { Consist = null });

        await _dialog.Activate();

        Assert.Equal(string.Format(Strings.preset_missing_vehicles.CurrentValue, 2), _dialog.Presets[0].ProblemText);
        Assert.Equal(Strings.preset_unreadable.CurrentValue, _dialog.Presets[1].ProblemText);
        Assert.All(_dialog.Presets, row => Assert.True(row.HasProblem));
    }

    [Fact]
    public async Task Apply_IsUnavailableForAPresetWithMissingVehicles()
    {
        GivenPresets(Preset("Night Riviera", missingVehicles: 2));
        await _dialog.Activate();

        _dialog.SelectedPreset = _dialog.Presets[0];

        Assert.False(_dialog.ApplyCommand.CanExecute(null));
        Assert.True(_dialog.DeletePresetCommand.CanExecute(null));
    }

    [Fact]
    public async Task Apply_ClosesWithThePresetsTrain()
    {
        var ready = Preset("Riviera Express");
        GivenPresets(ready);
        await _dialog.Activate();
        object? result = null;
        _dialog.CloseRequested += closed => result = closed;

        _dialog.ApplyCommand.Execute(null);

        Assert.Same(ready.Consist, result);
    }

    [Fact]
    public async Task DeletePreset_Confirmed_RemovesIt()
    {
        var first = Preset("Riviera Express");
        var second = Preset("Cornish Riviera");
        GivenPresets(first, second);
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(true);
        await _dialog.Activate();

        await _dialog.DeletePresetCommand.ExecuteAsync(null);

        _savedConsists.Received(1).Delete(first.Preset);
        Assert.Same(second, Assert.Single(_dialog.Presets).Preset);
        Assert.Same(second, _dialog.SelectedPreset?.Preset);
    }

    [Fact]
    public async Task DeletePreset_Declined_KeepsIt()
    {
        GivenPresets(Preset("Riviera Express"));
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(false);
        await _dialog.Activate();

        await _dialog.DeletePresetCommand.ExecuteAsync(null);

        _savedConsists.DidNotReceiveWithAnyArgs().Delete(default!);
        Assert.Single(_dialog.Presets);
    }

    [Fact]
    public async Task DeletingTheLastPreset_ShowsTheEmptyState()
    {
        GivenPresets(Preset("Riviera Express"));
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(true);
        await _dialog.Activate();

        await _dialog.DeletePresetCommand.ExecuteAsync(null);

        Assert.True(_dialog.HasNoPresets);
        Assert.Null(_dialog.SelectedPreset);
    }

    private void GivenPresets(params PresetConsist[] presets)
    {
        _savedConsists.GetPresets(Arg.Any<CancellationToken>()).Returns(presets.ToList());
    }

    private static PresetConsist Preset(string name, int missingVehicles = 0)
    {
        var preset = new SavedConsist
        {
            Name = name,
            LocomotiveName = "Class 47",
            ConsistElement = "<RailVehicles />",
        };

        return new PresetConsist
        {
            Preset = preset,
            Consist = TestData.PreloadConsist(name),
            MissingVehicles = missingVehicles,
        };
    }
}
