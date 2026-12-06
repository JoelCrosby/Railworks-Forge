using NSubstitute;

using RailworksForge.Core.Assets;

using RailworksForge.Core.Routes;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

public class ReplaceTrackViewModelTests
{
    private readonly ITrackService _tracks = Substitute.For<ITrackService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly ReplaceTrackViewModel _dialog;

    public ReplaceTrackViewModelTests()
    {
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(true);
        _dialog = new ReplaceTrackViewModel(TestData.Route(), _tracks, _dialogs);
    }

    [Fact]
    public async Task Activate_ListsEachRouteTrackWithTheAvailableProviders()
    {
        var concrete = new TrackBlueprint(TestData.Blueprint(@"RailNetwork\Track\Concrete.xml"));
        var timber = new TrackBlueprint(TestData.Blueprint(@"RailNetwork\Track\Timber.xml"));
        timber.Add();
        GivenRouteTracks(concrete, timber);

        await _dialog.Activate();

        Assert.Equal(2, _dialog.RouteTracks.Count);
        Assert.Same(concrete.Blueprint, _dialog.RouteTracks[0].RouteBlueprint);
        Assert.Equal(2, _dialog.RouteTracks[1].TrackCount);
        Assert.Equal(["DTG"], _dialog.RouteTracks[0].Providers);
    }

    [Fact]
    public async Task Activate_ShowsTheStepInProgressUntilTheTracksAreRead()
    {
        var finish = new TaskCompletionSource<List<TrackBlueprint>>();
        _tracks
            .GetRouteTrackBlueprints(Arg.Any<Route>(), Arg.Any<IProgress<RouteTrackProgress>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var progress = call.Arg<IProgress<RouteTrackProgress>>();

                progress.Report(new RouteTrackProgress { Stage = RouteTrackStage.ReadingNames, Completed = 3, Total = 4 });

                return finish.Task;
            });
        _tracks.GetProviders().Returns(["DTG"]);

        var activation = _dialog.Activate();
        var expectedDetail = string.Format(Strings.step_blueprints.CurrentValue, 3, 4);

        await Wait.Until(() => _dialog.Progress.Steps[1].Detail == expectedDetail, "progress to be reported");

        Assert.True(_dialog.Progress.Steps[0].IsDone);
        Assert.True(_dialog.Progress.Steps[1].IsActive);
        Assert.Equal(75, _dialog.Progress.Percentage);

        finish.SetResult([new TrackBlueprint(TestData.Blueprint())]);
        await activation;

        Assert.All(_dialog.Progress.Steps, step => Assert.True(step.IsDone));
    }

    [Fact]
    public async Task ReplaceTracks_IsDisabledUntilAReplacementIsChosen()
    {
        GivenRouteTracks(new TrackBlueprint(TestData.Blueprint()));
        await _dialog.Activate();

        Assert.False(_dialog.ReplaceTracksCommand.CanExecute(null));

        _dialog.RouteTracks[0].SelectedTrack = TestData.Track();

        Assert.True(_dialog.ReplaceTracksCommand.CanExecute(null));
    }

    [Fact]
    public async Task ReplaceTracks_ClosesWithEveryRouteTrackAndItsReplacement()
    {
        var concrete = new TrackBlueprint(TestData.Blueprint(@"RailNetwork\Track\Concrete.xml"));
        var timber = new TrackBlueprint(TestData.Blueprint(@"RailNetwork\Track\Timber.xml"));
        var replacement = TestData.Track();
        GivenRouteTracks(concrete, timber);
        await _dialog.Activate();
        _dialog.RouteTracks[0].SelectedTrack = replacement;
        object? result = null;
        _dialog.CloseRequested += value => result = value;

        await _dialog.ReplaceTracksCommand.ExecuteAsync(null);

        var request = Assert.IsType<ReplaceTracksRequest>(result);
        Assert.Equal(2, request.Replacements.Count);
        Assert.Same(replacement.Blueprint, request.Replacements[0].ReplacementBlueprint);
        Assert.Same(timber.Blueprint, request.Replacements[1].Blueprint);
        Assert.Null(request.Replacements[1].ReplacementBlueprint);
    }

    [Fact]
    public async Task ReplaceTracks_AsksFirstWithEachReplacementAndTheBackup()
    {
        var questions = new List<ConfirmationDialogViewModel>();
        var timber = new TrackBlueprint(TestData.Blueprint(@"RailNetwork\Track\Timber.xml"));
        timber.Add();
        GivenRouteTracks(new TrackBlueprint(TestData.Blueprint(@"RailNetwork\Track\Concrete.xml")), timber);
        _dialogs.Show(Arg.Do<ConfirmationDialogViewModel>(questions.Add)).Returns(true);
        await _dialog.Activate();
        _dialog.RouteTracks[1].SelectedTrack = TestData.Track("Slab Track");

        await _dialog.ReplaceTracksCommand.ExecuteAsync(null);

        var body = Assert.Single(questions).BodyText;

        Assert.Contains(string.Format(Strings.replace_track_confirm.CurrentValue, 1, 2, _dialog.Route.Name), body);
        Assert.Contains($"{_dialog.RouteTracks[1].Name} → Slab Track", body);
        Assert.DoesNotContain(_dialog.RouteTracks[0].Name, body);
        Assert.Contains(Strings.replace_track_confirm_backup.CurrentValue, body);
    }

    [Fact]
    public async Task ReplaceTracks_NotConfirmed_KeepsTheDialogOpen()
    {
        GivenRouteTracks(new TrackBlueprint(TestData.Blueprint()));
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(false);
        await _dialog.Activate();
        _dialog.RouteTracks[0].SelectedTrack = TestData.Track();
        var isClosed = false;
        _dialog.CloseRequested += _ => isClosed = true;

        await _dialog.ReplaceTracksCommand.ExecuteAsync(null);

        Assert.False(isClosed);
    }

    [Fact]
    public async Task ReplaceTracks_ManyReplacements_ListsTheFirstAndCountsTheRest()
    {
        var questions = new List<ConfirmationDialogViewModel>();
        var routeTracks = Enumerable.Range(0, 10).Select(
            index => new TrackBlueprint(TestData.Blueprint($@"RailNetwork\Track\T{index}.xml")));
        GivenRouteTracks(routeTracks.ToArray());
        _dialogs.Show(Arg.Do<ConfirmationDialogViewModel>(questions.Add)).Returns(true);
        await _dialog.Activate();

        foreach (var track in _dialog.RouteTracks)
        {
            track.SelectedTrack = TestData.Track();
        }

        await _dialog.ReplaceTracksCommand.ExecuteAsync(null);

        Assert.Contains(string.Format(Strings.and_more.CurrentValue, 2), Assert.Single(questions).BodyText);
    }

    [Fact]
    public async Task ReplaceTracks_IsDisabledWhileATrackIsStillLoading()
    {
        var release = new TaskCompletionSource<List<string>>();
        GivenRouteTracks(new TrackBlueprint(TestData.Blueprint()), new TrackBlueprint(TestData.Blueprint()));
        _tracks.GetProducts("DTG").Returns(_ => release.Task.Result);
        await _dialog.Activate();
        _dialog.RouteTracks[0].SelectedTrack = TestData.Track();

        _dialog.RouteTracks[1].SelectedProvider = "DTG";

        Assert.False(_dialog.ReplaceTracksCommand.CanExecute(null));

        release.SetResult(["WCML"]);
        await Wait.Until(() => !_dialog.RouteTracks[1].Loading.IsLoading, "the product load to finish");

        Assert.True(_dialog.ReplaceTracksCommand.CanExecute(null));
    }

    [Fact]
    public async Task ReplaceTracks_StaysAvailableWhenAnotherRowFailedToLoad()
    {
        GivenRouteTracks(new TrackBlueprint(TestData.Blueprint()), new TrackBlueprint(TestData.Blueprint()));
        _tracks.GetProducts("DTG").Returns(_ => throw new DirectoryNotFoundException("DTG"));
        await _dialog.Activate();
        _dialog.RouteTracks[0].SelectedTrack = TestData.Track();

        _dialog.RouteTracks[1].SelectedProvider = "DTG";
        await Wait.Until(() => _dialog.RouteTracks[1].Loading.HasError, "the product load to fail");

        Assert.True(_dialog.ReplaceTracksCommand.CanExecute(null));
    }

    [Fact]
    public async Task ChoosingTheSameProductInTwoRows_ReadsItsTracksOnce()
    {
        GivenRouteTracks(new TrackBlueprint(TestData.Blueprint()), new TrackBlueprint(TestData.Blueprint()));
        _tracks.GetProducts("DTG").Returns(["WCML"]);
        _tracks.GetTracks("DTG", "WCML", Arg.Any<CancellationToken>()).Returns(new ProductTracks([TestData.Track()], 0));
        await _dialog.Activate();

        foreach (var row in _dialog.RouteTracks)
        {
            row.SelectedProvider = "DTG";
            await Wait.Until(() => row.Products.Count == 1, "products to load");
            row.SelectedProduct = "WCML";
            await Wait.Until(() => row.Tracks.Count == 1, "tracks to load");
        }

        await _tracks.Received(1).GetTracks("DTG", "WCML", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReloadingRouteTracks_StopsThePreviousRowsLoading()
    {
        var release = new TaskCompletionSource<List<string>>();
        GivenRouteTracks(new TrackBlueprint(TestData.Blueprint()));
        _tracks.GetProducts("DTG").Returns(_ => release.Task.Result);
        await _dialog.Activate();
        var previousRow = _dialog.RouteTracks[0];
        previousRow.SelectedProvider = "DTG";

        await _dialog.Activate();

        Assert.NotSame(previousRow, _dialog.RouteTracks[0]);
        Assert.False(previousRow.Loading.IsLoading);
        release.SetResult([]);
    }

    [Fact]
    public async Task Deactivate_StopsEveryRowLoading()
    {
        var release = new TaskCompletionSource<List<string>>();
        GivenRouteTracks(new TrackBlueprint(TestData.Blueprint()));
        _tracks.GetProducts("DTG").Returns(_ => release.Task.Result);
        await _dialog.Activate();
        _dialog.RouteTracks[0].SelectedProvider = "DTG";

        _dialog.Deactivate();

        Assert.False(_dialog.RouteTracks[0].Loading.IsLoading);
        release.SetResult([]);
    }

    [Fact]
    public async Task Groups_PutProductsThatAreNotInstalledFirst()
    {
        var installed = RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml");
        var missing = RouteTrack("OldCo", "Legacy", @"RailNetwork\Track\Retro.xml");
        missing.IsInstalled = false;
        GivenRouteTracks(installed, missing);

        await _dialog.Activate();

        Assert.Equal(["OldCo / Legacy", "Kuju / RailSimulator"], _dialog.Groups.Select(group => group.Title));
        Assert.Same(_dialog.Groups[0].Tracks[0], _dialog.SelectedRouteTrack);
        Assert.True(_dialog.SelectedRouteTrack!.IsSelected);
        Assert.True(_dialog.SelectedRouteTrack.IsMissing);
    }

    [Fact]
    public async Task Filtering_NarrowsTheGroupsToMatchingRouteTracks()
    {
        GivenRouteTracks(
            RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            RouteTrack("RSC", "SettleCarlisle", @"RailNetwork\Track\Slab.xml"));
        await _dialog.Activate();

        _dialog.SearchTerm = "slab";

        var group = Assert.Single(_dialog.Groups);
        Assert.Equal("Slab", Assert.Single(group.Tracks).Name);
    }

    [Fact]
    public async Task RouteTracks_ShowTheirDisplayNameOrElseTheirFileName()
    {
        var named = RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\BH_Timber.xml");
        named.DisplayName = "Bullhead 95lb, timber sleepers";
        GivenRouteTracks(named, RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\FB_Slab.xml"));

        await _dialog.Activate();

        Assert.Equal(["Bullhead 95lb, timber sleepers", "FB_Slab"], _dialog.Groups[0].Tracks.Select(track => track.Name));
    }

    [Fact]
    public async Task Filtering_MatchesDisplayNames()
    {
        var named = RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\BH_Timber.xml");
        named.DisplayName = "Bullhead 95lb, timber sleepers";
        GivenRouteTracks(named, RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\FB_Slab.xml"));
        await _dialog.Activate();

        _dialog.SearchTerm = "bullhead";

        Assert.Equal("Bullhead 95lb, timber sleepers", Assert.Single(Assert.Single(_dialog.Groups).Tracks).Name);
    }

    [Fact]
    public async Task ChoosingATrack_IsCopiedToMatchingRouteTracksFromOtherProducts()
    {
        GivenRouteTracks(
            RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            RouteTrack("RSC", "SettleCarlisle", @"RailNetwork\Track\Timber.xml"),
            RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Slab.xml"));
        await _dialog.Activate();
        var (kuju, rsc, slab) = (_dialog.RouteTracks[0], _dialog.RouteTracks[1], _dialog.RouteTracks[2]);
        var concrete = TestData.Track("Concrete");

        _dialog.SelectedRouteTrack = kuju;
        Choose(kuju, concrete);

        Assert.Equal(1, _dialog.MatchingCount);
        Assert.Same(concrete, rsc.SelectedTrack);
        Assert.Null(slab.SelectedTrack);
        Assert.Equal(string.Format(Strings.replace_track_summary.CurrentValue, 2, 3, 2), _dialog.SummaryText);
    }

    [Fact]
    public async Task ChangingACopiedChoice_LeavesTheRouteTrackChosenByHand()
    {
        GivenRouteTracks(
            RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            RouteTrack("RSC", "SettleCarlisle", @"RailNetwork\Track\Timber.xml"));
        await _dialog.Activate();
        var (kuju, rsc) = (_dialog.RouteTracks[0], _dialog.RouteTracks[1]);
        var concrete = TestData.Track("Concrete");
        Choose(kuju, concrete);

        Choose(rsc, TestData.Track("Ballast"));

        Assert.Same(concrete, kuju.SelectedTrack);
    }

    [Fact]
    public async Task KeepingCurrentByHand_StopsMatchingRouteTracksCopyingOntoIt()
    {
        GivenRouteTracks(
            RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            RouteTrack("RSC", "SettleCarlisle", @"RailNetwork\Track\Timber.xml"));
        await _dialog.Activate();
        var (kuju, rsc) = (_dialog.RouteTracks[0], _dialog.RouteTracks[1]);
        rsc.KeepCurrentCommand.Execute(null);

        Choose(kuju, TestData.Track("Concrete"));

        Assert.Null(rsc.SelectedTrack);
    }

    [Fact]
    public async Task Groups_PutProductsWithSomeMissingBlueprintsFirst()
    {
        var missing = RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Removed.xml");
        missing.IsInstalled = false;
        GivenRouteTracks(
            RouteTrack("Armstrong", "TrackPack", @"RailNetwork\Track\Slab.xml"),
            RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            missing);

        await _dialog.Activate();

        Assert.Equal(["Kuju / RailSimulator", "Armstrong / TrackPack"], _dialog.Groups.Select(group => group.Title));
        Assert.Equal(string.Format(Strings.replace_track_some_missing.CurrentValue, 1), _dialog.Groups[0].MissingText);
        Assert.False(_dialog.Groups[1].HasMissing);
    }

    [Fact]
    public async Task ChoosingATrack_IsNotCopiedWhenTurnedOff()
    {
        GivenRouteTracks(
            RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            RouteTrack("RSC", "SettleCarlisle", @"RailNetwork\Track\Timber.xml"));
        await _dialog.Activate();
        _dialog.ApplyToMatching = false;

        Choose(_dialog.RouteTracks[0], TestData.Track("Concrete"));

        Assert.Null(_dialog.RouteTracks[1].SelectedTrack);
    }

    [Fact]
    public async Task SelectingAnotherRouteTrack_BrowsesTheLastUsedProduct()
    {
        GivenRouteTracks(
            RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            RouteTrack("Kuju", "RailSimulator", @"RailNetwork\Track\Slab.xml"));
        _tracks.GetProducts("DTG").Returns(["WCML"]);
        _tracks.GetTracks("DTG", "WCML", Arg.Any<CancellationToken>()).Returns(new ProductTracks([TestData.Track()], 0));
        await _dialog.Activate();
        _dialog.SelectRouteTrackCommand.Execute(_dialog.RouteTracks[0]);
        Choose(_dialog.RouteTracks[0], TestData.Track());

        _dialog.SelectRouteTrackCommand.Execute(_dialog.RouteTracks[1]);

        Assert.Equal([new RecentProduct("DTG", "WCML")], _dialog.RecentProducts);
        Assert.False(_dialog.RouteTracks[0].IsSelected);
        Assert.Equal("WCML", _dialog.RouteTracks[1].SelectedProduct);
        await Wait.Until(() => _dialog.RouteTracks[1].Tracks.Count == 1, "the recent product's tracks to load");
    }

    private static void Choose(SelectTrackViewModel row, Track track)
    {
        row.ChooseTrackCommand.Execute(new TrackOption(track));
    }

    private static TrackBlueprint RouteTrack(string provider, string product, string blueprintId)
    {
        return new TrackBlueprint(new Blueprint
        {
            BlueprintSetIdProvider = provider,
            BlueprintSetIdProduct = product,
            BlueprintId = blueprintId,
        });
    }

    private void GivenRouteTracks(params TrackBlueprint[] blueprints)
    {
        _tracks
            .GetRouteTrackBlueprints(Arg.Any<Route>(), Arg.Any<IProgress<RouteTrackProgress>>(), Arg.Any<CancellationToken>())
            .Returns([.. blueprints]);
        _tracks.GetProviders().Returns(["DTG"]);
    }
}
