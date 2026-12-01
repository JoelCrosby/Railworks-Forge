using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Routes;
using RailworksForge.Translations;
using RailworksForge.Util;

namespace RailworksForge.ViewModels;

// One route track in the replace tracks dialog. The provider and product only choose what the browser lists, so
// looking through another product keeps the replacement already chosen.
public partial class SelectTrackViewModel(TrackCatalog tracks) : ViewModelBase
{
    public List<string> Providers { get; init; } = [];

    public RangeObservableCollection<string> Products { get; } = [];

    public SearchableCollection<TrackOption> Tracks { get; } = new(static (option, term) => option.Matches(term));

    [ObservableProperty]
    public partial string? SelectedProvider { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChoosingProduct))]
    public partial string? SelectedProduct { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReplaced), nameof(IsMissing), nameof(ReplacementText))]
    public partial Track? SelectedTrack { get; set; }

    [ObservableProperty]
    public partial string? TrackSearchTerm { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoTracks), nameof(TrackSearchPlaceholder))]
    public partial bool HasLoadedTracks { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnreadableTracks), nameof(UnreadableTracksText))]
    public partial int UnreadableTrackCount { get; set; }

    public required int TrackCount { get; init; }

    public required Blueprint RouteBlueprint { get; init; }

    public bool IsInstalled { get; init; } = true;

    // Raised only for a choice the user makes on this row, never for one copied to it from a matching row.
    public event Action<SelectTrackViewModel, Track?>? TrackChosen;

    // Whether the user picked this row's replacement (or chose to keep it) themselves. Matching rows only copy a
    // choice onto rows without one, so a deliberate choice is never overwritten.
    public bool HasOwnChoice { get; private set; }

    public string? DisplayName { get; init; }

    public string Name => string.IsNullOrEmpty(DisplayName) ? GetName(RouteBlueprint.BlueprintId) : DisplayName;

    public bool Matches(string term)
    {
        return Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || Source.Contains(term, StringComparison.OrdinalIgnoreCase);
    }

    public string ProductName => $"{RouteBlueprint.BlueprintSetIdProvider} / {RouteBlueprint.BlueprintSetIdProduct}";

    public string Source => $"{ProductName} / {RouteBlueprint.BlueprintId}";

    public string SectionsText => string.Format(Strings.replace_track_sections.CurrentValue, TrackCount);

    public bool IsReplaced => SelectedTrack is not null;

    public bool IsMissing => !IsInstalled && SelectedTrack is null;

    public string ReplacementText => SelectedTrack switch
    {
        {} track => $"→ {track}",
        null when IsInstalled => Strings.replace_track_keep_current.CurrentValue,
        null => Strings.replace_track_needs_replacement.CurrentValue,
    };

    public bool IsChoosingProduct => SelectedProduct is null;

    public bool HasNoTracks => HasLoadedTracks && Tracks.Count == 0;

    public string TrackSearchPlaceholder => HasLoadedTracks
        ? string.Format(Strings.replace_track_search_count.CurrentValue, Tracks.Source.Count)
        : Strings.replace_track_search.CurrentValue;

    public bool HasUnreadableTracks => UnreadableTrackCount > 0;

    public string UnreadableTracksText => string.Format(Strings.replace_track_unreadable.CurrentValue, UnreadableTrackCount);

    public bool IsSameBlueprint(SelectTrackViewModel other)
    {
        return string.Equals(RouteBlueprint.BlueprintId, other.RouteBlueprint.BlueprintId, StringComparison.OrdinalIgnoreCase);
    }

    // Lists a product's tracks, keeping the current replacement.
    public void ShowProduct(string provider, string product)
    {
        SelectedProvider = provider;
        SelectedProduct = product;
    }

    // Opens the product of this row's replacement, or the given one, when nothing has been browsed yet.
    public void EnsureBrowsing(RecentProduct? fallback)
    {
        if (SelectedProvider is not null)
        {
            return;
        }

        if (SelectedTrack is {} track)
        {
            ShowProduct(track.Blueprint.BlueprintSetIdProvider, track.Blueprint.BlueprintSetIdProduct);
        }
        else if (fallback is not null)
        {
            ShowProduct(fallback.Provider, fallback.Product);
        }
    }

    // Takes a replacement chosen on a matching row, without passing it on again.
    public void Follow(Track? track)
    {
        SelectedTrack = track;
    }

    [RelayCommand]
    private void ChooseTrack(TrackOption option)
    {
        Choose(option.Track);
    }

    [RelayCommand]
    private void KeepCurrent()
    {
        Choose(null);
    }

    private void Choose(Track? track)
    {
        HasOwnChoice = true;
        SelectedTrack = track;
        TrackChosen?.Invoke(this, track);
    }

    partial void OnSelectedTrackChanged(Track? value)
    {
        MarkSelectedOption();
    }

    partial void OnTrackSearchTermChanged(string? value)
    {
        Tracks.Filter(value);
        OnPropertyChanged(nameof(HasNoTracks));
    }

    partial void OnSelectedProviderChanged(string? value)
    {
        Loading.Cancel();
        SelectedProduct = null;
        Products.Clear();

        if (value is null)
        {
            return;
        }

        _ = Loading.RunAsync(
            Strings.loading_products.CurrentValue,
            _ => Task.FromResult(tracks.GetProducts(value)),
            Products.ReplaceWith);
    }

    partial void OnSelectedProductChanged(string? value)
    {
        Loading.Cancel();
        HasLoadedTracks = false;
        UnreadableTrackCount = 0;
        ShowTracks([]);

        var provider = SelectedProvider;

        if (value is null || provider is null)
        {
            return;
        }

        // Choosing both at once cancels the product listing, so it is read again alongside the tracks.
        var needsProducts = Products.Count == 0;

        _ = Loading.RunAsync(
            Strings.loading_track_blueprints.CurrentValue,
            async token =>
            {
                var products = needsProducts ? tracks.GetProducts(provider) : null;
                var productTracks = await tracks.GetTracks(provider, value, token);

                return (Products: products, Tracks: productTracks);
            },
            result =>
            {
                if (result.Products is {} products)
                {
                    Products.ReplaceWith(products);
                }

                // Set last, so whatever waits on it sees the tracks already listed.
                UnreadableTrackCount = result.Tracks.UnreadableCount;
                ShowTracks(result.Tracks.Tracks);
                HasLoadedTracks = true;
            });
    }

    private void ShowTracks(List<Track> productTracks)
    {
        Tracks.Reset(productTracks.ConvertAll(track => new TrackOption(track)));
        MarkSelectedOption();
        OnPropertyChanged(nameof(HasNoTracks));
        OnPropertyChanged(nameof(TrackSearchPlaceholder));
    }

    private void MarkSelectedOption()
    {
        var selected = SelectedTrack?.Blueprint;

        foreach (var option in Tracks.Source)
        {
            option.IsSelected = option.Track.Blueprint.Equals(selected);
        }
    }

    private static string GetName(string blueprintId)
    {
        var name = blueprintId.AsSpan();
        var separator = name.LastIndexOfAny('\\', '/');

        if (separator >= 0)
        {
            name = name[(separator + 1)..];
        }

        if (name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^4];
        }

        return name.ToString();
    }
}

public partial class TrackOption(Track track) : ObservableObject
{
    public Track Track { get; } = track;

    public string Name => Track.ToString();

    public string BlueprintId => Track.Blueprint.BlueprintId;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public bool Matches(string term)
    {
        return Name.Contains(term, StringComparison.OrdinalIgnoreCase)
            || BlueprintId.Contains(term, StringComparison.OrdinalIgnoreCase);
    }
}

public record RecentProduct(string Provider, string Product)
{
    public string Title => $"{Provider} / {Product}";
}
