using NSubstitute;

using RailworksForge.Core.Routes;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

public class SelectTrackViewModelTests
{
    private readonly ITrackService _tracks = Substitute.For<ITrackService>();
    private readonly SelectTrackViewModel _selectTrack;

    public SelectTrackViewModelTests()
    {
        _selectTrack = new SelectTrackViewModel(new TrackCatalog(_tracks))
        {
            Providers = ["DTG", "Armstrong Powerhouse"],
            RouteBlueprint = TestData.Blueprint(@"RailNetwork\Track\Old.xml"),
            TrackCount = 12,
        };
    }

    [Fact]
    public async Task SelectingAProvider_LoadsItsProducts()
    {
        _tracks.GetProducts("DTG").Returns(["WCML", "ECML"]);

        _selectTrack.SelectedProvider = "DTG";

        await Wait.Until(() => _selectTrack.Products.Count == 2, "products to load");
        Assert.Equal(["WCML", "ECML"], _selectTrack.Products);
    }

    [Fact]
    public async Task SelectingAProduct_LoadsItsTracks()
    {
        var track = TestData.Track();
        _tracks.GetProducts("DTG").Returns(["WCML"]);
        _tracks.GetTracks("DTG", "WCML", Arg.Any<CancellationToken>()).Returns(new ProductTracks([track], 0));
        _selectTrack.SelectedProvider = "DTG";
        await Wait.Until(() => _selectTrack.Products.Count == 1, "products to load");

        _selectTrack.SelectedProduct = "WCML";

        await Wait.Until(() => _selectTrack.Tracks.Count == 1, "tracks to load");
        Assert.Same(track, _selectTrack.Tracks[0].Track);
    }

    [Fact]
    public async Task ChangingProvider_ClearsTheProductButKeepsTheReplacement()
    {
        _tracks.GetProducts(Arg.Any<string>()).Returns(["WCML"]);
        _tracks.GetTracks("DTG", "WCML", Arg.Any<CancellationToken>()).Returns(new ProductTracks([TestData.Track()], 0));
        _selectTrack.ShowProduct("DTG", "WCML");
        await Wait.Until(() => _selectTrack.Tracks.Count == 1, "tracks to load");
        _selectTrack.ChooseTrackCommand.Execute(_selectTrack.Tracks[0]);

        _selectTrack.SelectedProvider = "Armstrong Powerhouse";

        Assert.Null(_selectTrack.SelectedProduct);
        Assert.Empty(_selectTrack.Tracks);
        Assert.NotNull(_selectTrack.SelectedTrack);
    }

    [Fact]
    public async Task ShowProduct_LoadsTheProductsAndTracksTogether()
    {
        _tracks.GetProducts("DTG").Returns(["WCML", "ECML"]);
        _tracks.GetTracks("DTG", "ECML", Arg.Any<CancellationToken>()).Returns(new ProductTracks([TestData.Track()], 0));

        _selectTrack.ShowProduct("DTG", "ECML");

        await Wait.Until(() => _selectTrack.Tracks.Count == 1, "tracks to load");
        Assert.Equal(["WCML", "ECML"], _selectTrack.Products);
        Assert.Equal("ECML", _selectTrack.SelectedProduct);
    }

    [Fact]
    public async Task ChoosingATrack_MarksItAndReportsTheChoice()
    {
        var timber = TestData.Track("Timber");
        var concrete = TestData.Track("Concrete");
        _tracks.GetProducts("DTG").Returns(["WCML"]);
        _tracks.GetTracks("DTG", "WCML", Arg.Any<CancellationToken>()).Returns(new ProductTracks([timber, concrete], 0));
        _selectTrack.ShowProduct("DTG", "WCML");
        await Wait.Until(() => _selectTrack.Tracks.Count == 2, "tracks to load");
        Track? reported = null;
        _selectTrack.TrackChosen += (_, chosen) => reported = chosen;

        _selectTrack.ChooseTrackCommand.Execute(_selectTrack.Tracks[1]);

        Assert.Same(concrete, _selectTrack.SelectedTrack);
        Assert.Equal([false, true], _selectTrack.Tracks.Select(option => option.IsSelected));
        Assert.Same(concrete, reported);
        Assert.True(_selectTrack.HasOwnChoice);
    }

    [Fact]
    public async Task SearchingTracks_FiltersByNameOrBlueprintAndKeepsTheChoice()
    {
        var timber = TestData.Track("Timber");
        _tracks.GetProducts("DTG").Returns(["WCML"]);
        _tracks.GetTracks("DTG", "WCML", Arg.Any<CancellationToken>()).Returns(new ProductTracks([timber, TestData.Track("Concrete")], 0));
        _selectTrack.ShowProduct("DTG", "WCML");
        await Wait.Until(() => _selectTrack.Tracks.Count == 2, "tracks to load");
        _selectTrack.ChooseTrackCommand.Execute(_selectTrack.Tracks[0]);

        _selectTrack.TrackSearchTerm = "concrete";

        Assert.Equal("Concrete", Assert.Single(_selectTrack.Tracks).Name);
        Assert.Same(timber, _selectTrack.SelectedTrack);

        _selectTrack.TrackSearchTerm = "nothing";

        Assert.True(_selectTrack.HasNoTracks);
    }

    [Fact]
    public async Task LoadingTracks_CountsThemInTheSearchPlaceholder()
    {
        _tracks.GetProducts("DTG").Returns(["WCML"]);
        _tracks.GetTracks("DTG", "WCML", Arg.Any<CancellationToken>()).Returns(new ProductTracks([TestData.Track("Timber"), TestData.Track("Concrete")], 0));
        var changed = new List<string?>();
        _selectTrack.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _selectTrack.ShowProduct("DTG", "WCML");
        await Wait.Until(() => _selectTrack.HasLoadedTracks, "tracks to load");

        Assert.Equal(string.Format(Strings.replace_track_search_count.CurrentValue, 2), _selectTrack.TrackSearchPlaceholder);
        Assert.Contains(nameof(SelectTrackViewModel.TrackSearchPlaceholder), changed);
    }

    [Fact]
    public async Task LoadingTracks_ReportsBlueprintsThatCouldNotBeRead()
    {
        _tracks.GetProducts("DTG").Returns(["WCML", "ECML"]);
        _tracks.GetTracks("DTG", "WCML", Arg.Any<CancellationToken>()).Returns(new ProductTracks([TestData.Track()], 3));
        _tracks.GetTracks("DTG", "ECML", Arg.Any<CancellationToken>()).Returns(ProductTracks.Empty);

        _selectTrack.ShowProduct("DTG", "WCML");
        await Wait.Until(() => _selectTrack.HasLoadedTracks, "tracks to load");

        Assert.True(_selectTrack.HasUnreadableTracks);
        Assert.Equal(string.Format(Strings.replace_track_unreadable.CurrentValue, 3), _selectTrack.UnreadableTracksText);

        _selectTrack.SelectedProduct = "ECML";

        Assert.False(_selectTrack.HasUnreadableTracks);
    }

    [Fact]
    public void KeepCurrent_ClearsTheReplacement()
    {
        _selectTrack.Follow(TestData.Track());

        _selectTrack.KeepCurrentCommand.Execute(null);

        Assert.Null(_selectTrack.SelectedTrack);
        Assert.Equal("Old", _selectTrack.Name);
    }

    [Fact]
    public void ClearingTheProvider_LoadsNothing()
    {
        _selectTrack.SelectedProvider = "DTG";
        _selectTrack.SelectedProvider = null;

        Assert.Empty(_selectTrack.Products);
        Assert.False(_selectTrack.Loading.IsLoading);
    }
}
