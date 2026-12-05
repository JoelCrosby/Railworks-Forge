using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Consists;
using RailworksForge.Services;
using RailworksForge.Translations;
using RailworksForge.Util;

namespace RailworksForge.ViewModels;

public partial class ApplyPresetViewModel(
    ISavedConsistService savedConsists,
    IDialogService dialogs) : DialogViewModel<PreloadConsist>
{
    public RangeObservableCollection<PresetViewModel> Presets { get; } = [];

    public bool HasPresets => Presets.Count > 0;

    public bool HasNoPresets => !HasPresets && Loading.IsIdle;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeletePresetCommand))]
    public partial PresetViewModel? SelectedPreset { get; set; }

    private bool CanApplySelectedPreset => SelectedPreset is { CanApply: true };

    private bool HasSelectedPreset => SelectedPreset is not null;

    protected override Task OnActivated()
    {
        Loading.PropertyChanged -= OnLoadingChanged;
        Loading.PropertyChanged += OnLoadingChanged;

        return Loading.RunAsync(Strings.loading_presets.CurrentValue, savedConsists.GetPresets, ShowPresets);
    }

    protected override void OnDeactivated()
    {
        Loading.PropertyChanged -= OnLoadingChanged;
    }

    private void OnLoadingChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasNoPresets));
    }

    private void ShowPresets(List<PresetConsist> presets)
    {
        var rows = presets.ConvertAll(preset => new PresetViewModel(preset));

        Presets.ReplaceWith(rows);
        SelectedPreset = rows.FirstOrDefault(row => row.CanApply);
        NotifyPresetStates();
    }

    [RelayCommand(CanExecute = nameof(CanApplySelectedPreset))]
    private void Apply()
    {
        Close(SelectedPreset!.Preset.Consist!);
    }

    [RelayCommand(CanExecute = nameof(HasSelectedPreset))]
    private async Task DeletePreset()
    {
        var row = SelectedPreset!;
        var confirmation = new ConfirmationDialogViewModel
        {
            Title = Strings.delete_preset.CurrentValue,
            BodyText = string.Format(Strings.confirm_delete_preset.CurrentValue, row.Name),
            AcceptLabel = Strings.delete_preset.CurrentValue,
        };

        var isConfirmed = await dialogs.Show(confirmation);

        if (!isConfirmed)
        {
            return;
        }

        savedConsists.Delete(row.Preset.Preset);
        Presets.Remove(row);
        SelectedPreset = Presets.FirstOrDefault(preset => preset.CanApply);
        NotifyPresetStates();
    }

    private void NotifyPresetStates()
    {
        OnPropertyChanged(nameof(HasPresets));
        OnPropertyChanged(nameof(HasNoPresets));
    }
}
