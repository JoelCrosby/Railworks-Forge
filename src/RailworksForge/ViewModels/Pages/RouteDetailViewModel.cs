using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

using Avalonia.Media.Imaging;
using Avalonia.Threading;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Echoes;

using RailworksForge.Core.Content;
using RailworksForge.Core.Scenarios;
using RailworksForge.Services;
using RailworksForge.Translations;
using RailworksForge.Util;

namespace RailworksForge.ViewModels;

public partial class RouteDetailViewModel(
    RouteViewModel route,
    IScenarioService scenarioService,
    IRouteActionsService routeActions,
    IContentOriginService contentOrigins,
    IImageService images,
    INavigationService navigation,
    ILauncherService launcher,
    IClipboardService clipboard,
    IDispatcher dispatcher,
    ScenarioProgressViewModel progress) : ViewModelBase
{
    private readonly BackgroundImageLoader _imageLoader = new();

    public RouteViewModel Route { get; } = route;

    public ScenarioProgressViewModel Progress { get; } = progress;

    public SearchableCollection<ScenarioRowViewModel> Scenarios { get; } = new(row => row.Scenario.SearchIndex);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenScenarioCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopyScenarioNameCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenScenarioInExplorerCommand))]
    public partial ScenarioRowViewModel? SelectedScenario { get; set; }

    [ObservableProperty]
    public partial string? SearchTerm { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SearchPlaceholder))]
    public partial int ScenarioCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CompletedText))]
    [NotifyPropertyChangedFor(nameof(OutOfDateCompletedText))]
    public partial int CompletedCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShowingAll))]
    [NotifyPropertyChangedFor(nameof(IsShowingNotCompleted))]
    [NotifyPropertyChangedFor(nameof(IsShowingCompleted))]
    public partial CompletionFilter Completion { get; set; }

    [ObservableProperty]
    public partial string? Season { get; set; }

    [ObservableProperty]
    public partial SourceFilter Source { get; set; }

    [ObservableProperty]
    public partial bool HasScenarioSources { get; set; }

    public string SearchPlaceholder => string.Format(Strings.search_scenarios.CurrentValue, ScenarioCount);

    public string ScenarioCountText => string.Format(Strings.scenario_count.CurrentValue, ScenarioCount);

    public string CompletedText => string.Format(Strings.completed_count.CurrentValue, CompletedCount);

    public string OutOfDateCompletedText => string.Format(Strings.completed_count_out_of_date.CurrentValue, CompletedCount);

    public bool IsShowingAll => Completion is CompletionFilter.All;

    public bool IsShowingNotCompleted => Completion is CompletionFilter.NotCompleted;

    public bool IsShowingCompleted => Completion is CompletionFilter.Completed;

    public bool ShowsNoMatches => Scenarios.Count == 0 && ScenarioCount > 0;

    public override string StatusText => string.Format(Strings.scenario_count.CurrentValue, Scenarios.Count);

    private bool HasSelectedScenario => SelectedScenario is not null;

    private bool IsIdle => Loading.IsIdle;

    protected override Task OnActivated()
    {
        scenarioService.PlayerInfoUpdated -= OnPlayerInfoUpdated;
        scenarioService.PlayerInfoUpdated += OnPlayerInfoUpdated;
        Progress.PropertyChanged -= OnProgressChanged;
        Progress.PropertyChanged += OnProgressChanged;
        ApplyProgress();
        TranslationProvider.OnCultureChanged -= OnCultureChanged;
        TranslationProvider.OnCultureChanged += OnCultureChanged;
        Loading.PropertyChanged -= OnLoadingChanged;
        Loading.PropertyChanged += OnLoadingChanged;

        return Loading.RunAsync(
            Strings.loading_scenarios.CurrentValue,
            token => Task.FromResult(scenarioService.GetScenarios(Route.Model, token)),
            ShowScenarios);
    }

    protected override void OnDeactivated()
    {
        _imageLoader.Cancel();
        scenarioService.PlayerInfoUpdated -= OnPlayerInfoUpdated;
        Progress.PropertyChanged -= OnProgressChanged;
        TranslationProvider.OnCultureChanged -= OnCultureChanged;
        Loading.PropertyChanged -= OnLoadingChanged;
    }

    private void OnLoadingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LoadingOperation.IsLoading))
        {
            ChangeRouteImageCommand.NotifyCanExecuteChanged();
        }
    }

    private void OnProgressChanged(object? sender, PropertyChangedEventArgs e)
    {
        ApplyProgress();
    }

    private void ApplyProgress()
    {
        ShowCompletionCommand.NotifyCanExecuteChanged();

        if (!Progress.HasProgress)
        {
            Completion = CompletionFilter.All;
        }
    }

    private void OnCultureChanged(object? sender, CultureInfo culture)
    {
        OnPropertyChanged(nameof(SearchPlaceholder));
        OnPropertyChanged(nameof(ScenarioCountText));
        OnPropertyChanged(nameof(CompletedText));
        OnPropertyChanged(nameof(OutOfDateCompletedText));
        OnPropertyChanged(nameof(StatusText));
    }

    partial void OnSearchTermChanged(string? value)
    {
        Scenarios.Filter(value);
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ShowsNoMatches));
    }

    partial void OnScenarioCountChanged(int value)
    {
        OnPropertyChanged(nameof(ScenarioCountText));
    }

    partial void OnCompletionChanged(CompletionFilter value)
    {
        ApplyFilters();
    }

    partial void OnSeasonChanged(string? value)
    {
        ApplyFilters();
    }

    partial void OnSourceChanged(SourceFilter value)
    {
        ApplyFilters();
    }

    // The chips hide when no scenario has a known source, which would leave a chosen filter with no way to clear it.
    partial void OnHasScenarioSourcesChanged(bool value)
    {
        if (!value)
        {
            Source = SourceFilter.All;
        }
    }

    private bool CanShowCompletion(CompletionFilter filter)
    {
        return filter is CompletionFilter.All || Progress.HasProgress;
    }

    [RelayCommand(CanExecute = nameof(CanShowCompletion))]
    private void ShowCompletion(CompletionFilter filter)
    {
        Completion = filter;
    }

    [RelayCommand]
    private void ToggleSeason(string season)
    {
        var isCurrentSeason = Season == season;

        Season = isCurrentSeason ? null : season;
    }

    [RelayCommand]
    private void ToggleSource(SourceFilter filter)
    {
        var isCurrentSource = Source == filter;

        Source = isCurrentSource ? SourceFilter.All : filter;
    }

    private void ApplyFilters()
    {
        var completion = Completion;
        var season = Season;
        var source = Source;

        bool Matches(ScenarioRowViewModel row)
        {
            var matchesCompletion = MatchesCompletion(row, completion);
            var matchesSeason = MatchesSeason(row, season);
            var matchesSource = SourceFilters.Matches(source, row.Origin);

            return matchesCompletion && matchesSeason && matchesSource;
        }

        Scenarios.Where(Matches);
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ShowsNoMatches));
    }

    private static bool MatchesCompletion(ScenarioRowViewModel row, CompletionFilter filter)
    {
        var isCompleted = row.IsCompleted;

        return filter switch
        {
            CompletionFilter.Completed => isCompleted,
            CompletionFilter.NotCompleted => !isCompleted,
            _ => true,
        };
    }

    private static bool MatchesSeason(ScenarioRowViewModel row, string? season)
    {
        var hasSeasonFilter = season is not null;

        return !hasSeasonFilter || row.Scenario.Season == season;
    }

    private void CountCompleted()
    {
        CompletedCount = Scenarios.Source.Count(row => row.IsCompleted);
    }

    private void ShowScenarios(List<Scenario> scenarios)
    {
        scenarioService.RefreshPlayerInfo(scenarios);

        var rows = scenarios.ConvertAll(CreateRow);

        Scenarios.Reset(rows);
        ScenarioCount = rows.Count;
        HasScenarioSources = rows.Exists(row => row.Origin.Source is not ContentSource.None);
        CountCompleted();
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ShowsNoMatches));
        LoadLocomotiveImages(rows);
    }

    private ScenarioRowViewModel CreateRow(Scenario scenario)
    {
        var origin = contentOrigins.ForScenario(scenario);

        return new ScenarioRowViewModel(scenario, origin);
    }

    private void OnPlayerInfoUpdated()
    {
        dispatcher.Post(RefreshPlayerInfo);
    }

    private void RefreshPlayerInfo()
    {
        var scenarios = Scenarios.Source.Select(row => row.Scenario);

        scenarioService.RefreshPlayerInfo(scenarios);

        foreach (var row in Scenarios.Source)
        {
            row.RefreshPlayerInfo();
        }

        CountCompleted();
        ApplyFilters();
    }

    [RelayCommand(CanExecute = nameof(HasSelectedScenario))]
    private void OpenScenario()
    {
        navigation.ShowScenario(SelectedScenario!.Scenario);
    }

    [RelayCommand(CanExecute = nameof(HasSelectedScenario))]
    private Task CopyScenarioName()
    {
        return clipboard.SetText(SelectedScenario!.Scenario.Name);
    }

    [RelayCommand(CanExecute = nameof(HasSelectedScenario))]
    private void OpenScenarioInExplorer()
    {
        launcher.OpenDirectory(SelectedScenario!.Scenario.BrowsableDirectoryPath);
    }

    [RelayCommand]
    private void ViewOnSteam()
    {
        if (Route.Origin.SteamUrl is {} url)
        {
            launcher.OpenUri(url);
        }
    }

    [RelayCommand]
    private void OpenInExplorer()
    {
        launcher.OpenDirectory(Route.DirectoryPath);
    }

    [RelayCommand]
    private Task ReplaceTrack()
    {
        return routeActions.ReplaceTrack(Route, Loading);
    }

    [RelayCommand]
    private Task EditRouteDetails()
    {
        return routeActions.EditDetails(Route, Loading);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ChangeRouteImage()
    {
        return routeActions.ChangeImage(Route, Loading);
    }

    [RelayCommand]
    private Task CheckAssets()
    {
        return routeActions.CheckAssets(Route);
    }

    private void LoadLocomotiveImages(List<ScenarioRowViewModel> rows)
    {
        _imageLoader.Load(rows, ReadLocomotiveImage, (row, image) => row.LocomotiveImage = image);
    }

    private Bitmap? ReadLocomotiveImage(ScenarioRowViewModel row)
    {
        var hasPlayerConsist = row.Scenario.PlayerConsist is { BlueprintId.Length: > 0 };

        return hasPlayerConsist ? images.GetBlueprintImage(row.Scenario.PlayerConsist) : null;
    }
}
