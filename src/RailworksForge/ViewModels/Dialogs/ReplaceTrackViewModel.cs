using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Routes;
using RailworksForge.Services;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public partial class ReplaceTrackViewModel : DialogViewModel<ReplaceTracksRequest>
{
    private const int MaxRecentProducts = 4;

    private const int ListedReplacementLimit = 8;

    private readonly ITrackService _tracks;

    private readonly IDialogService _dialogs;

    private TrackCatalog? _catalog;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRouteTracks), nameof(HasNoRouteTracks), nameof(SummaryText))]
    public partial List<SelectTrackViewModel> RouteTracks { get; set; } = [];

    [ObservableProperty]
    public partial List<RouteTrackGroup> Groups { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedRouteTrack), nameof(MatchingCount), nameof(HasMatching), nameof(ApplyToMatchingText))]
    public partial SelectTrackViewModel? SelectedRouteTrack { get; set; }

    [ObservableProperty]
    public partial string? SearchTerm { get; set; }

    [ObservableProperty]
    public partial bool ApplyToMatching { get; set; } = true;

    public ReplaceTrackViewModel(Route route, ITrackService tracks, IDialogService dialogs)
    {
        Route = route;
        _tracks = tracks;
        _dialogs = dialogs;

        Loading.PropertyChanged += OnReplaceStateChanged;
        RecentProducts.CollectionChanged += (_, _) => OnPropertyChanged(nameof(HasRecentProducts));
    }

    public Route Route { get; }

    public ProgressStepsViewModel Progress { get; } = new();

    public ObservableCollection<RecentProduct> RecentProducts { get; } = [];

    public string Subtitle => string.Format(Strings.replace_track_subtitle.CurrentValue, Route.Name);

    public bool HasRouteTracks => RouteTracks.Count > 0;

    public bool HasNoRouteTracks => !Loading.IsLoading && !Loading.HasError && RouteTracks.Count == 0;

    public bool HasRecentProducts => RecentProducts.Count > 0;

    public bool HasSelectedRouteTrack => SelectedRouteTrack is not null;

    public int MatchingCount => SelectedRouteTrack is {} selected ? CountMatching(selected) : 0;

    public bool HasMatching => MatchingCount > 0;

    public string ApplyToMatchingText => string.Format(Strings.replace_track_apply_matching.CurrentValue, MatchingCount);

    public string SummaryText
    {
        get
        {
            var replaced = 0;
            var sections = 0;

            foreach (var track in RouteTracks)
            {
                if (track.SelectedTrack is not null)
                {
                    replaced++;
                    sections += track.TrackCount;
                }
            }

            return string.Format(Strings.replace_track_summary.CurrentValue, replaced, RouteTracks.Count, sections);
        }
    }

    private bool CanReplaceTracks
    {
        get
        {
            var isReady = !Loading.IsLoading && !Loading.HasError;
            var hasSelection = false;

            // A row whose product failed to load has no selection and is left as it is, so only a load still in
            // progress holds the command back.
            foreach (var track in RouteTracks)
            {
                if (track.Loading.IsLoading)
                {
                    return false;
                }

                hasSelection |= track.SelectedTrack is not null;
            }

            return isReady && hasSelection;
        }
    }

    protected override Task OnActivated()
    {
        _catalog?.Dispose();
        _catalog = new TrackCatalog(_tracks);

        Progress.Reset([Strings.replace_track_step_network.CurrentValue, Strings.replace_track_step_names.CurrentValue]);

        return Loading.RunAsync(Strings.loading_route_tracks.CurrentValue, GetRouteTracks, ShowRouteTracks);
    }

    protected override void OnDeactivated()
    {
        foreach (var track in RouteTracks)
        {
            track.Deactivate();
        }

        _catalog?.Dispose();
    }

    partial void OnRouteTracksChanged(List<SelectTrackViewModel> oldValue, List<SelectTrackViewModel> newValue)
    {
        foreach (var track in oldValue)
        {
            track.PropertyChanged -= OnRouteTrackChanged;
            track.Loading.PropertyChanged -= OnReplaceStateChanged;
            track.TrackChosen -= OnTrackChosen;
            track.Deactivate();
        }

        foreach (var track in newValue)
        {
            track.PropertyChanged += OnRouteTrackChanged;
            track.Loading.PropertyChanged += OnReplaceStateChanged;
            track.TrackChosen += OnTrackChosen;
        }

        RebuildGroups();
        SelectedRouteTrack = Groups.FirstOrDefault()?.Tracks.FirstOrDefault();
        ReplaceTracksCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedRouteTrackChanged(SelectTrackViewModel? oldValue, SelectTrackViewModel? newValue)
    {
        oldValue?.IsSelected = false;

        if (newValue is null)
        {
            return;
        }

        newValue.IsSelected = true;
        newValue.EnsureBrowsing(RecentProducts.FirstOrDefault());
    }

    partial void OnSearchTermChanged(string? value)
    {
        RebuildGroups();
    }

    private void OnRouteTrackChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SelectTrackViewModel.SelectedTrack) || sender is not SelectTrackViewModel row)
        {
            return;
        }

        if (row.SelectedTrack is {} track)
        {
            Remember(track.Blueprint);
        }

        foreach (var group in Groups)
        {
            group.Refresh();
        }

        OnPropertyChanged(nameof(SummaryText));
        ReplaceTracksCommand.NotifyCanExecuteChanged();
    }

    // Rows sharing a blueprint path, from other products, take the choice unless the user has chosen for them.
    private void OnTrackChosen(SelectTrackViewModel source, Track? chosen)
    {
        if (!ApplyToMatching)
        {
            return;
        }

        foreach (var track in RouteTracks)
        {
            var isFollowing = track != source
                && track.IsSameBlueprint(source)
                && !track.HasOwnChoice;

            if (isFollowing)
            {
                track.Follow(chosen);
            }
        }
    }

    private void OnReplaceStateChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender == Loading)
        {
            OnPropertyChanged(nameof(HasNoRouteTracks));
        }

        ReplaceTracksCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void SelectRouteTrack(SelectTrackViewModel track)
    {
        SelectedRouteTrack = track;
    }

    [RelayCommand]
    private void BrowseRecent(RecentProduct product)
    {
        SelectedRouteTrack?.ShowProduct(product.Provider, product.Product);
    }

    [RelayCommand(CanExecute = nameof(CanReplaceTracks))]
    private async Task ReplaceTracks()
    {
        var isConfirmed = await _dialogs.Show(CreateConfirmation());

        if (!isConfirmed)
        {
            return;
        }

        var request = new ReplaceTracksRequest
        {
            Replacements = RouteTracks.ConvertAll(track => new TrackReplacement
            {
                Blueprint = track.RouteBlueprint,
                ReplacementBlueprint = track.SelectedTrack?.Blueprint,
            }),
        };

        Close(request);
    }

    private ConfirmationDialogViewModel CreateConfirmation()
    {
        var replaced = RouteTracks.FindAll(track => track.SelectedTrack is not null);
        var sections = replaced.Sum(track => track.TrackCount);
        var question = string.Format(Strings.replace_track_confirm.CurrentValue, replaced.Count, sections, Route.Name);
        var lines = replaced
            .Take(ListedReplacementLimit)
            .Select(track => $"{track.Name} → {track.SelectedTrack}")
            .ToList();
        var unlistedCount = replaced.Count - lines.Count;

        if (unlistedCount > 0)
        {
            lines.Add(string.Format(Strings.and_more.CurrentValue, unlistedCount));
        }

        var replacements = string.Join('\n', lines);

        return new ConfirmationDialogViewModel
        {
            Title = Strings.replace_tracks.CurrentValue,
            BodyText = $"{question}\n\n{replacements}\n\n{Strings.replace_track_confirm_backup.CurrentValue}",
            AcceptLabel = Strings.replace_tracks.CurrentValue,
        };
    }

    private void Remember(Blueprint blueprint)
    {
        var product = new RecentProduct(blueprint.BlueprintSetIdProvider, blueprint.BlueprintSetIdProduct);
        var index = RecentProducts.IndexOf(product);

        if (index == 0)
        {
            return;
        }

        if (index > 0)
        {
            RecentProducts.RemoveAt(index);
        }

        RecentProducts.Insert(0, product);

        if (RecentProducts.Count > MaxRecentProducts)
        {
            RecentProducts.RemoveAt(RecentProducts.Count - 1);
        }
    }

    private int CountMatching(SelectTrackViewModel selected)
    {
        var count = 0;

        foreach (var track in RouteTracks)
        {
            if (track != selected && track.IsSameBlueprint(selected))
            {
                count++;
            }
        }

        return count;
    }

    // Products with route tracks that are not installed come first, since those need a replacement.
    private void RebuildGroups()
    {
        var term = SearchTerm?.Trim();

        Groups = RouteTracks
            .Where(track => string.IsNullOrEmpty(term) || track.Matches(term))
            .GroupBy(track => track.ProductName)
            .Select(group => new RouteTrackGroup(group.Key, group.OrderBy(track => track.Name, StringComparer.CurrentCultureIgnoreCase).ToList()))
            .OrderByDescending(group => group.HasMissing)
            .ThenBy(group => group.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private void ShowRouteTracks(List<SelectTrackViewModel> tracks)
    {
        Progress.Complete();
        RouteTracks = tracks;
    }

    private void ShowProgress(RouteTrackProgress progress)
    {
        if (!Loading.IsLoading)
        {
            return;
        }

        var isReadingNames = progress.Stage is RouteTrackStage.ReadingNames;
        var detail = isReadingNames
            ? string.Format(Strings.step_blueprints.CurrentValue, progress.Completed, progress.Total)
            : string.Empty;

        Progress.Show(isReadingNames ? 1 : 0, progress.Completed, progress.Total, detail);
    }

    // There is nothing to choose from until the route's tracks are read, so cancelling closes the dialog.
    [RelayCommand]
    private void CancelLoading()
    {
        Loading.Cancel();
        RequestClose(null);
    }

    private async Task<List<SelectTrackViewModel>> GetRouteTracks(CancellationToken cancellationToken)
    {
        var progress = new Progress<RouteTrackProgress>(ShowProgress);
        var blueprints = await _tracks.GetRouteTrackBlueprints(Route, progress, cancellationToken);
        var providers = _tracks.GetProviders();
        var catalog = _catalog ?? throw new InvalidOperationException("route tracks are only loaded while active");

        return blueprints
            .Select(blueprint => new SelectTrackViewModel(catalog)
            {
                Providers = providers,
                RouteBlueprint = blueprint.Blueprint,
                TrackCount = blueprint.Count,
                IsInstalled = blueprint.IsInstalled,
                DisplayName = blueprint.DisplayName,
            })
            .ToList();
    }
}

public partial class RouteTrackGroup(string title, List<SelectTrackViewModel> tracks) : ObservableObject
{
    public string Title { get; } = title;

    public List<SelectTrackViewModel> Tracks { get; } = tracks;

    public bool HasMissing => Tracks.Exists(track => !track.IsInstalled);

    // The whole product, or only some of its blueprints, may be missing.
    public string? MissingText
    {
        get
        {
            var missing = Tracks.Count(track => !track.IsInstalled);

            return missing == Tracks.Count
                ? Strings.missing_asset_not_installed.CurrentValue
                : string.Format(Strings.replace_track_some_missing.CurrentValue, missing);
        }
    }

    public string ReplacedText
    {
        get
        {
            var replaced = Tracks.Count(track => track.SelectedTrack is not null);

            return string.Format(Strings.replace_track_replaced_count.CurrentValue, replaced, Tracks.Count);
        }
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(ReplacedText));
    }
}
