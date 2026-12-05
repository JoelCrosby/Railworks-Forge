using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Scenarios;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public partial class DuplicateScenarioViewModel : DialogViewModel<string>
{
    public DuplicateScenarioViewModel(Scenario scenario)
    {
        Hint = string.Format(Strings.duplicate_scenario_hint.CurrentValue, scenario.Name);
        Name = string.Format(Strings.duplicate_scenario_default_name.CurrentValue, scenario.Name);
    }

    public string Hint { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DuplicateCommand))]
    public partial string? Name { get; set; }

    private bool HasName => !string.IsNullOrWhiteSpace(Name);

    [RelayCommand(CanExecute = nameof(HasName))]
    private void Duplicate()
    {
        Close(Name!.Trim());
    }
}
