using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Vehicles;
using RailworksForge.Services;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public partial class ReplaceScenarioVehicleViewModel : DialogViewModel<RouteVehicleReplacement>
{
    private const int ReplacementLimit = 200;

    private const int ListedScenarioLimit = 8;

    private readonly IReadOnlyList<Scenario> _scenarios;

    private readonly IRouteVehicleService _routeVehicles;

    private readonly IVehicleIndexService _vehicleIndexes;

    private readonly IDialogService _dialogs;

    private List<RouteVehicleItem> _allVehicles = [];

    public ReplaceScenarioVehicleViewModel(
        Route route,
        IReadOnlyList<Scenario> scenarios,
        IRouteVehicleService routeVehicles,
        IVehicleIndexService vehicleIndexes,
        IDialogService dialogs)
    {
        Route = route;
        _scenarios = scenarios;
        _routeVehicles = routeVehicles;
        _vehicleIndexes = vehicleIndexes;
        _dialogs = dialogs;

        Loading.PropertyChanged += (_, _) => OnPropertyChanged(nameof(HasNoVehicles));
        ReplacementLoading.PropertyChanged += (_, _) => OnPropertyChanged(nameof(HasNoReplacements));
    }

    public Route Route { get; }

    public LoadingOperation ReplacementLoading { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasVehicles), nameof(HasNoVehicles))]
    public partial List<RouteVehicleItem> Vehicles { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedVehicle))]
    [NotifyCanExecuteChangedFor(nameof(ReplaceCommand))]
    public partial RouteVehicleItem? SelectedVehicle { get; set; }

    [ObservableProperty]
    public partial string? SearchTerm { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoReplacements))]
    public partial List<RollingStockEntry> Replacements { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ReplacementText))]
    [NotifyCanExecuteChangedFor(nameof(ReplaceCommand))]
    public partial RollingStockEntry? SelectedReplacement { get; set; }

    [ObservableProperty]
    public partial string? ReplacementSearchTerm { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SummaryText))]
    public partial List<ScenarioChoiceViewModel> ScenarioChoices { get; set; } = [];

    public string Subtitle => string.Format(Strings.replace_vehicle_subtitle.CurrentValue, Route.Name);

    public bool HasVehicles => Vehicles.Count > 0;

    public bool HasNoVehicles => !Loading.IsLoading && !Loading.HasError && _allVehicles.Count == 0;

    public bool HasSelectedVehicle => SelectedVehicle is not null;

    public bool HasNoReplacements => !ReplacementLoading.IsLoading && Replacements.Count == 0;

    public string? ReplacementText => SelectedReplacement is {} replacement
        ? string.Format(Strings.replace_vehicle_with.CurrentValue, replacement.Name)
        : Strings.replace_vehicle_choose_replacement.CurrentValue;

    public string SummaryText => string.Format(
        Strings.replace_vehicle_summary.CurrentValue,
        IncludedScenarios.Count,
        ScenarioChoices.Count);

    private List<Scenario> IncludedScenarios => ScenarioChoices
        .Where(choice => choice.IsIncluded)
        .Select(choice => choice.Scenario)
        .ToList();

    private bool CanReplace
    {
        get
        {
            var target = SelectedVehicle?.Usage.Blueprint;
            var replacement = SelectedReplacement?.Blueprint;
            var hasScenarios = ScenarioChoices.Exists(choice => choice.IsIncluded);
            var isSameVehicle = BlueprintComparer.IgnoreCase.Equals(target, replacement);

            return target is not null && replacement is not null && hasScenarios && !isSameVehicle;
        }
    }

    protected override async Task OnActivated()
    {
        await Task.WhenAll(LoadVehicles(), SearchReplacements());
    }

    protected override void OnDeactivated()
    {
        Loading.Cancel();
        ReplacementLoading.Cancel();
    }

    private Task LoadVehicles()
    {
        return Loading.RunAsync(Strings.loading_route_vehicles.CurrentValue, ReadVehicles, ShowVehicles);
    }

    private async Task<List<RouteVehicleItem>> ReadVehicles(CancellationToken cancellationToken)
    {
        var usage = await _routeVehicles.GetVehicleUsage(_scenarios, cancellationToken);

        return usage
            .Select(vehicle => new RouteVehicleItem(vehicle))
            .OrderBy(vehicle => vehicle.IsInstalled)
            .ThenBy(vehicle => vehicle.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private void ShowVehicles(List<RouteVehicleItem> vehicles)
    {
        _allVehicles = vehicles;
        FilterVehicles();
        SelectedVehicle = Vehicles.FirstOrDefault();
        OnPropertyChanged(nameof(HasNoVehicles));
    }

    partial void OnSearchTermChanged(string? value)
    {
        FilterVehicles();
    }

    private void FilterVehicles()
    {
        var term = SearchTerm?.Trim().ToLowerInvariant();
        var hasTerm = !string.IsNullOrEmpty(term);

        Vehicles = hasTerm ? _allVehicles.FindAll(vehicle => vehicle.SearchIndex.Contains(term!)) : _allVehicles;
    }

    partial void OnSelectedVehicleChanged(RouteVehicleItem? oldValue, RouteVehicleItem? newValue)
    {
        oldValue?.IsSelected = false;
        newValue?.IsSelected = true;

        foreach (var choice in ScenarioChoices)
        {
            choice.PropertyChanged -= OnScenarioChoiceChanged;
        }

        var choices = newValue?.Usage.Scenarios
            .Select(scenario => new ScenarioChoiceViewModel(scenario))
            .ToList() ?? [];

        foreach (var choice in choices)
        {
            choice.PropertyChanged += OnScenarioChoiceChanged;
        }

        ScenarioChoices = choices;
    }

    private void OnScenarioChoiceChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(SummaryText));
        ReplaceCommand.NotifyCanExecuteChanged();
    }

    partial void OnReplacementSearchTermChanged(string? value)
    {
        _ = SearchReplacements();
    }

    private Task SearchReplacements()
    {
        var search = ReplacementSearchTerm;
        var index = _vehicleIndexes.GetCurrentIndex();

        return ReplacementLoading.RunAsync(Strings.vehicle_searching.CurrentValue, async token =>
        {
            await Task.Delay(150, token);

            return await index.SearchAsync(search, ReplacementLimit, token);
        }, result => Replacements = result.Vehicles);
    }

    [RelayCommand]
    private void SelectVehicle(RouteVehicleItem vehicle)
    {
        SelectedVehicle = vehicle;
    }

    [RelayCommand]
    private void IncludeAllScenarios(bool isIncluded)
    {
        foreach (var choice in ScenarioChoices)
        {
            choice.IsIncluded = isIncluded;
        }
    }

    [RelayCommand(CanExecute = nameof(CanReplace))]
    private async Task Replace()
    {
        var target = SelectedVehicle!;
        var replacement = SelectedReplacement!;
        var scenarios = IncludedScenarios;
        var isConfirmed = await _dialogs.Show(CreateConfirmation(target, replacement, scenarios));

        if (!isConfirmed)
        {
            return;
        }

        Close(new RouteVehicleReplacement
        {
            Target = target.Usage.Blueprint,
            Replacement = replacement,
            Scenarios = scenarios,
        });
    }

    private ConfirmationDialogViewModel CreateConfirmation(
        RouteVehicleItem target,
        RollingStockEntry replacement,
        List<Scenario> scenarios)
    {
        var question = string.Format(
            Strings.replace_vehicle_confirm.CurrentValue,
            target.Name,
            replacement.Name,
            scenarios.Count);
        var lines = scenarios.Take(ListedScenarioLimit).Select(scenario => scenario.Name).ToList();
        var unlistedCount = scenarios.Count - lines.Count;

        if (unlistedCount > 0)
        {
            lines.Add(string.Format(Strings.and_more.CurrentValue, unlistedCount));
        }

        var scenarioList = string.Join('\n', lines);

        return new ConfirmationDialogViewModel
        {
            Title = Strings.replace_vehicle.CurrentValue,
            BodyText = $"{question}\n\n{scenarioList}\n\n{Strings.replace_vehicle_confirm_backup.CurrentValue}",
            AcceptLabel = Strings.replace_vehicle.CurrentValue,
        };
    }
}

public partial class RouteVehicleItem(RouteVehicleUsage usage) : ObservableObject
{
    public RouteVehicleUsage Usage { get; } = usage;

    public bool IsInstalled => Usage.IsInstalled;

    public bool IsMissing => !IsInstalled;

    public string Name => Usage.Name;

    public string ProductText => $@"{Usage.Blueprint.BlueprintSetIdProvider}\{Usage.Blueprint.BlueprintSetIdProduct}";

    public string BlueprintId => Usage.Blueprint.BlueprintId;

    public string UsageText => string.Format(
        Strings.replace_vehicle_usage.CurrentValue,
        Usage.VehicleCount,
        Usage.Scenarios.Count);

    public string SearchIndex { get; } = $"{usage.Name} {usage.Blueprint.BlueprintSetIdProvider} {usage.Blueprint.BlueprintSetIdProduct} {usage.Blueprint.BlueprintId}".ToLowerInvariant();

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

public partial class ScenarioChoiceViewModel(Scenario scenario) : ObservableObject
{
    public Scenario Scenario { get; } = scenario;

    [ObservableProperty]
    public partial bool IsIncluded { get; set; } = true;
}
