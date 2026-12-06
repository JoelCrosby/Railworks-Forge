using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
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

using Serilog;

namespace RailworksForge.ViewModels;

public partial class RouteDetailViewModel(
    RouteViewModel route,
    IScenarioService scenarioService,
    IScenarioContentService contentService,
    IRouteActionsService routeActions,
    IContentOriginService contentOrigins,
    IImageService images,
    INavigationService navigation,
    ILauncherService launcher,
    IClipboardService clipboard,
    IDialogService dialogs,
    IDispatcher dispatcher,
    ScenarioProgressViewModel progress) : ViewModelBase
{
    private readonly BackgroundImageLoader _imageLoader = new();

    // Kept only for this visit, so a full check's results outlive the rows being rebuilt after a duplication.
    private readonly Dictionary<string, ScenarioContentStatus> _contentStatuses = new(StringComparer.OrdinalIgnoreCase);

    private Dictionary<string, ScenarioRowViewModel> _rowsById = new(StringComparer.OrdinalIgnoreCase);

    public RouteViewModel Route { get; } = route;

    public ScenarioProgressViewModel Progress { get; } = progress;

    public SearchableCollection<ScenarioRowViewModel> Scenarios { get; } = new(row => row.Scenario.SearchIndex);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenScenarioCommand))]
    [NotifyCanExecuteChangedFor(nameof(CopyScenarioNameCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenScenarioInExplorerCommand))]
    [NotifyCanExecuteChangedFor(nameof(DuplicateScenarioCommand))]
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

    [ObservableProperty]
    public partial bool ShowsMissingContentOnly { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MissingContentText))]
    [NotifyPropertyChangedFor(nameof(HasMissingContent))]
    [NotifyPropertyChangedFor(nameof(ShowsAllContentInstalled))]
    public partial int MissingContentCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsAllContentInstalled))]
    public partial bool HasContentErrors { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsAllContentInstalled))]
    public partial bool HasCheckedAllContent { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ContentCheckProgressText))]
    public partial int ContentCheckCompleted { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ContentCheckProgressText))]
    public partial int ContentCheckTotal { get; set; }

    public string SearchPlaceholder => string.Format(Strings.search_scenarios.CurrentValue, ScenarioCount);

    public string ScenarioCountText => string.Format(Strings.scenario_count.CurrentValue, ScenarioCount);

    public string CompletedText => string.Format(Strings.completed_count.CurrentValue, CompletedCount);

    public string OutOfDateCompletedText => string.Format(Strings.completed_count_out_of_date.CurrentValue, CompletedCount);

    public string MissingContentText => string.Format(
        Strings.scenarios_missing_content.CurrentValue,
        MissingContentCount);

    public string ContentCheckProgressText =>
        string.Format(Strings.checking_scenarios_progress.CurrentValue, ContentCheckCompleted, ContentCheckTotal);

    public bool HasMissingContent => MissingContentCount > 0;

    public bool ShowsAllContentInstalled => HasCheckedAllContent && MissingContentCount == 0 && !HasContentErrors;

    public bool IsShowingAll => Completion is CompletionFilter.All;

    public bool IsShowingNotCompleted => Completion is CompletionFilter.NotCompleted;

    public bool IsShowingCompleted => Completion is CompletionFilter.Completed;

    public bool ShowsNoMatches => Scenarios.Count == 0 && ScenarioCount > 0;

    public override string StatusText => string.Format(Strings.scenario_count.CurrentValue, Scenarios.Count);

    private bool HasSelectedScenario => SelectedScenario is not null;

    private bool IsIdle => Loading.IsIdle;

    private bool CanDuplicateScenario => HasSelectedScenario && IsIdle;

    private bool CanCheckAllContent => IsIdle && ScenarioCount > 0;

    private bool CanReplaceVehicle => IsIdle && ScenarioCount > 0;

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

        return LoadScenarios();
    }

    private Task LoadScenarios()
    {
        CheckRequiredContentCommand.Cancel();
        CheckAllContentCommand.Cancel();
        _contentStatuses.Clear();
        HasCheckedAllContent = false;

        return Loading.RunAsync(
            Strings.loading_scenarios.CurrentValue,
            token => Task.FromResult(scenarioService.GetScenarios(Route.Model, token)),
            ShowScenarios);
    }

    protected override void OnDeactivated()
    {
        _imageLoader.Cancel();
        CheckRequiredContentCommand.Cancel();
        CheckAllContentCommand.Cancel();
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
            RestoreBackupCommand.NotifyCanExecuteChanged();
            DuplicateScenarioCommand.NotifyCanExecuteChanged();
            CheckAllContentCommand.NotifyCanExecuteChanged();
            ReplaceVehicleCommand.NotifyCanExecuteChanged();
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
        OnPropertyChanged(nameof(MissingContentText));
        OnPropertyChanged(nameof(ContentCheckProgressText));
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
        CheckAllContentCommand.NotifyCanExecuteChanged();
        ReplaceVehicleCommand.NotifyCanExecuteChanged();
    }

    partial void OnShowsMissingContentOnlyChanged(bool value)
    {
        ApplyFilters();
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

    [RelayCommand]
    private void ToggleMissingContent()
    {
        ShowsMissingContentOnly = !ShowsMissingContentOnly;
    }

    private void ApplyFilters()
    {
        var completion = Completion;
        var season = Season;
        var source = Source;
        var missingContentOnly = ShowsMissingContentOnly;

        bool Matches(ScenarioRowViewModel row)
        {
            var matchesCompletion = MatchesCompletion(row, completion);
            var matchesSeason = MatchesSeason(row, season);
            var matchesSource = SourceFilters.Matches(source, row.Origin);
            var matchesContent = !missingContentOnly || row.HasMissingContent;

            return matchesCompletion && matchesSeason && matchesSource && matchesContent;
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

        _rowsById = IndexRows(rows);
        Scenarios.Reset(rows);
        ScenarioCount = rows.Count;
        HasScenarioSources = rows.Exists(row => row.Origin.Source is not ContentSource.None);
        CountCompleted();
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(ShowsNoMatches));
        LoadLocomotiveImages(rows);
        CountMissingContent();
        CheckAllContentCommand.Cancel();
        CheckRequiredContentCommand.Execute(null);
    }

    private ScenarioRowViewModel CreateRow(Scenario scenario)
    {
        var origin = contentOrigins.ForScenario(scenario);

        return new ScenarioRowViewModel(scenario, origin)
        {
            ContentStatus = _contentStatuses.GetValueOrDefault(scenario.Id),
        };
    }

    private static Dictionary<string, ScenarioRowViewModel> IndexRows(List<ScenarioRowViewModel> rows)
    {
        var index = new Dictionary<string, ScenarioRowViewModel>(rows.Count, StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            index.TryAdd(row.Scenario.Id, row);
        }

        return index;
    }

    // Runs on every visit: it reads only what loading the scenarios already parsed, so it costs no more file reads.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task CheckRequiredContent(CancellationToken cancellationToken)
    {
        var scenarios = Scenarios.Source.Select(row => row.Scenario).ToList();

        try
        {
            var statuses = await Task.Run(
                () => contentService.CheckRequiredContent(scenarios, cancellationToken),
                cancellationToken);

            dispatcher.Post(() => ApplyRequiredContent(statuses, cancellationToken));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            Log.Warning(exception, "Could not check the content of the scenarios on {Route}", Route.Name);
        }
    }

    private void ApplyRequiredContent(List<ScenarioContentStatus> statuses, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        foreach (var status in statuses)
        {
            var hasFullResult = _contentStatuses.TryGetValue(status.ScenarioId, out var existing)
                && existing.Check is ScenarioContentCheck.Full;

            if (!hasFullResult)
            {
                SetContentStatus(status);
            }
        }

        CountMissingContent();

        // Refiltering rebuilds the list, which would drop the selection when the filter isn't even on.
        if (ShowsMissingContentOnly)
        {
            ApplyFilters();
        }
    }

    [RelayCommand(CanExecute = nameof(CanCheckAllContent))]
    private async Task CheckAllContent(CancellationToken cancellationToken)
    {
        var scenarios = Scenarios.Source.Select(row => row.Scenario).ToList();
        var progress = new DispatchedProgress<ScenarioContentProgress>(
            dispatcher,
            value => ApplyContentProgress(value, cancellationToken));

        CheckRequiredContentCommand.Cancel();
        ContentCheckCompleted = 0;
        ContentCheckTotal = scenarios.Count;

        try
        {
            await Task.Run(
                () => contentService.CheckAllContent(scenarios, progress, cancellationToken),
                cancellationToken);

            dispatcher.Post(() => HasCheckedAllContent = !cancellationToken.IsCancellationRequested);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            Log.Error(exception, "Could not check the content of the scenarios on {Route}", Route.Name);
        }
    }

    private void ApplyContentProgress(ScenarioContentProgress progress, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        var wasMissingContent = _rowsById.GetValueOrDefault(progress.Status.ScenarioId)?.HasMissingContent ?? false;

        ContentCheckCompleted = Math.Max(ContentCheckCompleted, progress.Completed);
        SetContentStatus(progress.Status);
        CountMissingContent();

        var visibilityChanged = ShowsMissingContentOnly && wasMissingContent != progress.Status.HasMissingContent;

        if (visibilityChanged)
        {
            ApplyFilters();
        }
    }

    private void SetContentStatus(ScenarioContentStatus status)
    {
        _contentStatuses[status.ScenarioId] = status;

        if (_rowsById.TryGetValue(status.ScenarioId, out var row))
        {
            row.ContentStatus = status;
        }
    }

    private void CountMissingContent()
    {
        MissingContentCount = Scenarios.Source.Count(row => row.HasMissingContent);
        HasContentErrors = Scenarios.Source.Any(row => row.HasContentError);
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

    [RelayCommand(CanExecute = nameof(CanDuplicateScenario))]
    private async Task DuplicateScenario()
    {
        var original = SelectedScenario!.Scenario;
        var name = await dialogs.Show(new DuplicateScenarioViewModel(original));

        if (name is null)
        {
            return;
        }

        await Loading.RunAsync(
            Strings.duplicating_scenario.CurrentValue,
            token => scenarioService.Duplicate(original, name, token),
            ShowDuplicate,
            allowRetry: false);
    }

    private void ShowDuplicate(Scenario copy)
    {
        var scenarios = Scenarios.Source
            .Select(row => row.Scenario)
            .Append(copy)
            .OrderBy(scenario => scenario.Name)
            .ToList();

        ShowScenarios(scenarios);

        var copyRow = Scenarios.Source.First(row => row.Scenario.Id == copy.Id);
        var isCopyHidden = !Scenarios.Contains(copyRow);

        if (isCopyHidden)
        {
            ClearFilters();
        }

        SelectedScenario = copyRow;
    }

    private void ClearFilters()
    {
        SearchTerm = null;
        Completion = CompletionFilter.All;
        Season = null;
        Source = SourceFilter.All;
        ShowsMissingContentOnly = false;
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

    // The list is read again after a change, since a replaced lead vehicle changes a scenario's locomotive.
    [RelayCommand(CanExecute = nameof(CanReplaceVehicle))]
    private async Task ReplaceVehicle()
    {
        var scenarios = Scenarios.Source.Select(row => row.Scenario).ToList();
        var outcome = await routeActions.ReplaceVehicle(Route, scenarios, Loading);

        if (outcome is null)
        {
            return;
        }

        if (outcome.ChangedScenarios > 0)
        {
            await LoadScenarios();
        }

        if (outcome.FailureText is {} failure)
        {
            Loading.ShowError(failure);
        }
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

    [RelayCommand]
    private Task ExportContentReport()
    {
        var target = new ContentReportTarget(Route.Model, null);
        var dialog = dialogs.Create<ExportContentReportViewModel>(target);

        return dialogs.Show(dialog);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task RestoreBackup()
    {
        return routeActions.RestoreBackup(Route, Loading);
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
