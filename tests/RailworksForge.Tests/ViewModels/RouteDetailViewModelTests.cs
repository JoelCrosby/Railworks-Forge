using NSubstitute;

using RailworksForge.Core.Common;
using RailworksForge.Core.Content;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

public class RouteDetailViewModelTests
{
    private readonly RouteViewModel _route = new(TestData.Route());
    private readonly IScenarioService _scenarios = Substitute.For<IScenarioService>();
    private readonly IRouteService _routes = Substitute.For<IRouteService>();
    private readonly ITrackService _tracks = Substitute.For<ITrackService>();
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly ILauncherService _launcher = Substitute.For<ILauncherService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IContentOriginService _origins = Fakes.ContentOrigins();
    private readonly IImageService _images = Substitute.For<IImageService>();
    private readonly Scenario _first = TestData.Scenario("1A01 Euston - Glasgow");
    private readonly Scenario _second = TestData.Scenario("1S96 Willesden - Shieldmuir");
    private readonly RouteDetailViewModel _page;

    public RouteDetailViewModelTests()
    {
        _scenarios.GetScenarios(_route.Model, Arg.Any<CancellationToken>()).Returns([_first, _second]);

        _page = new RouteDetailViewModel(
            _route,
            _scenarios,
            _routes,
            _tracks,
            _origins,
            _images,
            _navigation,
            _dialogs,
            _launcher,
            _clipboard,
            Fakes.ImmediateDispatcher());
    }

    [Fact]
    public async Task Activate_ListsTheRoutesScenariosWithPlayerInfo()
    {
        await _page.Activate();

        Assert.Equal([_first, _second], _page.Scenarios.Select(row => row.Scenario));
        Assert.Equal(2, _page.ScenarioCount);
        _scenarios.Received(1).RefreshPlayerInfo(Arg.Is<IEnumerable<Scenario>>(scenarios => scenarios.Count() == 2));
    }

    [Fact]
    public async Task CompletionFilter_ShowsOnlyMatchingScenarios()
    {
        _first.PlayerInfo = new ScenarioPlayerInfo
        {
            ScenarioId = _first.Id,
            Score = 100,
            Completion = "CompletedSuccessfully",
            MedalsAwarded = 1,
        };
        await _page.Activate();

        _page.ShowCompletionCommand.Execute(CompletionFilter.Completed);

        Assert.Same(_first, Assert.Single(_page.Scenarios).Scenario);
        Assert.Equal(1, _page.CompletedCount);

        _page.ShowCompletionCommand.Execute(CompletionFilter.NotCompleted);

        Assert.Same(_second, Assert.Single(_page.Scenarios).Scenario);
    }

    [Fact]
    public async Task ToggleSeason_FiltersBySeasonAndTogglesOff()
    {
        var winter = TestData.Scenario("1S96 Willesden - Shieldmuir") with { Season = "Winter" };
        _scenarios.GetScenarios(_route.Model, Arg.Any<CancellationToken>()).Returns([_first, winter]);
        await _page.Activate();

        _page.ToggleSeasonCommand.Execute("Winter");

        Assert.Same(winter, Assert.Single(_page.Scenarios).Scenario);

        _page.ToggleSeasonCommand.Execute("Winter");

        Assert.Equal(2, _page.Scenarios.Count);
    }

    [Fact]
    public async Task ToggleSource_FiltersByEachScenariosOwnSourceAndTogglesOff()
    {
        _origins.ForScenario(_first).Returns(ContentOrigin.FromWorkshop(3001));
        await _page.Activate();

        _page.ToggleSourceCommand.Execute(SourceFilter.Workshop);

        Assert.True(_page.HasScenarioSources);
        Assert.Same(_first, Assert.Single(_page.Scenarios).Scenario);

        _page.ToggleSourceCommand.Execute(SourceFilter.Other);

        Assert.Same(_second, Assert.Single(_page.Scenarios).Scenario);

        _page.ToggleSourceCommand.Execute(SourceFilter.Other);

        Assert.Equal(SourceFilter.All, _page.Source);
        Assert.Equal(2, _page.Scenarios.Count);
    }

    [Fact]
    public async Task Activate_HasNoScenarioSourcesWhenNoneAreKnown()
    {
        await _page.Activate();

        Assert.False(_page.HasScenarioSources);
    }

    [Fact]
    public void ViewOnSteam_OpensTheRoutesStorePage()
    {
        var origin = ContentOrigin.FromDlc(new SteamAddOn(65255, "Settle to Carlisle"));
        var dlcRoute = new RouteViewModel(TestData.Route(), origin);
        var page = new RouteDetailViewModel(
            dlcRoute,
            _scenarios,
            _routes,
            _tracks,
            _origins,
            Substitute.For<IImageService>(),
            _navigation,
            _dialogs,
            _launcher,
            _clipboard,
            Fakes.ImmediateDispatcher());

        page.ViewOnSteamCommand.Execute(null);

        _launcher.Received().OpenUri("steam://store/65255");
    }

    [Fact]
    public void ViewOnSteam_DoesNothingWithoutAStorePage()
    {
        _page.ViewOnSteamCommand.Execute(null);

        _launcher.DidNotReceiveWithAnyArgs().OpenUri(default!);
    }

    [Fact]
    public async Task Activate_ClearsTheSourceFilterWhenNoScenarioHasASource()
    {
        _origins.ForScenario(_first).Returns(ContentOrigin.FromWorkshop(3001));
        await _page.Activate();
        _page.ToggleSourceCommand.Execute(SourceFilter.Workshop);
        _origins.ForScenario(_first).Returns(ContentOrigin.None);
        _page.Deactivate();

        await _page.Activate();

        Assert.Equal(SourceFilter.All, _page.Source);
        Assert.Equal(2, _page.Scenarios.Count);
    }

    [Fact]
    public async Task SearchTerm_FiltersScenarios()
    {
        await _page.Activate();

        _page.SearchTerm = "willesden";

        Assert.Same(_second, Assert.Single(_page.Scenarios).Scenario);
    }

    [Fact]
    public async Task PlayerInfoUpdate_RefreshesTheRowsWhileShown()
    {
        await _page.Activate();
        var updated = TestData.PlayerInfo(score: 75);
        _scenarios
            .When(service => service.RefreshPlayerInfo(Arg.Any<IEnumerable<Scenario>>()))
            .Do(call => call.Arg<IEnumerable<Scenario>>().ToList().ForEach(scenario => scenario.SetPlayerInfo(updated)));

        _scenarios.PlayerInfoUpdated += Raise.Event<Action>();

        Assert.All(_page.Scenarios, row => Assert.Same(updated, row.PlayerInfo));
    }

    [Fact]
    public async Task Deactivate_StopsListeningForPlayerInfo()
    {
        await _page.Activate();
        _page.Deactivate();
        _scenarios.ClearReceivedCalls();

        _scenarios.PlayerInfoUpdated += Raise.Event<Action>();

        _scenarios.DidNotReceiveWithAnyArgs().RefreshPlayerInfo(default!);
    }

    [Fact]
    public async Task ActivatingTwice_RefreshesPlayerInfoOncePerUpdate()
    {
        await _page.Activate();
        await _page.Activate();
        _scenarios.ClearReceivedCalls();

        _scenarios.PlayerInfoUpdated += Raise.Event<Action>();

        _scenarios.ReceivedWithAnyArgs(1).RefreshPlayerInfo(default!);
    }

    [Fact]
    public async Task ScenarioCommands_NeedASelectedScenario()
    {
        Assert.False(_page.OpenScenarioCommand.CanExecute(null));
        Assert.False(_page.CopyScenarioNameCommand.CanExecute(null));
        Assert.False(_page.OpenScenarioInExplorerCommand.CanExecute(null));

        await _page.Activate();
        _page.SelectedScenario = _page.Scenarios[0];

        Assert.True(_page.OpenScenarioCommand.CanExecute(null));
        Assert.True(_page.CopyScenarioNameCommand.CanExecute(null));
        Assert.True(_page.OpenScenarioInExplorerCommand.CanExecute(null));
    }

    [Fact]
    public async Task ScenarioCommands_ActOnTheSelectedScenario()
    {
        await _page.Activate();
        _page.SelectedScenario = _page.Scenarios[1];

        _page.OpenScenarioCommand.Execute(null);
        await _page.CopyScenarioNameCommand.ExecuteAsync(null);
        _page.OpenScenarioInExplorerCommand.Execute(null);

        _navigation.Received(1).ShowScenario(_second);
        await _clipboard.Received(1).SetText(_second.Name);
        _launcher.Received(1).OpenDirectory(_second.BrowsableDirectoryPath);
    }

    [Fact]
    public void OpenInExplorer_OpensTheRouteDirectory()
    {
        _page.OpenInExplorerCommand.Execute(null);

        _launcher.Received(1).OpenDirectory(_route.DirectoryPath);
    }

    [Fact]
    public async Task ReplaceTrack_ReplacesTheChosenTracks()
    {
        var request = new ReplaceTracksRequest { Replacements = [] };
        var dialog = new ReplaceTrackViewModel(_route.Model, _tracks);
        _dialogs.Create<ReplaceTrackViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns(request);

        await _page.ReplaceTrackCommand.ExecuteAsync(null);

        await _tracks.Received(1).ReplaceTracks(_route.Model, request);
    }

    [Fact]
    public async Task ReplaceTrack_CancelledDialog_ReplacesNothing()
    {
        var dialog = new ReplaceTrackViewModel(_route.Model, _tracks);
        _dialogs.Create<ReplaceTrackViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns((ReplaceTracksRequest?)null);

        await _page.ReplaceTrackCommand.ExecuteAsync(null);

        await _tracks.DidNotReceiveWithAnyArgs().ReplaceTracks(default!, default!);
    }

    [Fact]
    public async Task EditRouteDetails_SavesTheEditedDetailsAndRenamesTheRoute()
    {
        var details = new RouteDetails { Name = LocalisedText.From((GameLanguage.English, "West Coast Main Line")) };
        var edited = details with { Name = LocalisedText.From((GameLanguage.English, "WCML South")) };
        var renamed = _route.Model with { Name = "WCML South" };
        _routes.GetDetails(_route.Model).Returns(details);
        _dialogs.Show(Arg.Any<EditRouteDetailsViewModel>()).Returns(edited);
        _routes.UpdateDetails(_route.Model, edited).Returns(renamed);

        await _page.EditRouteDetailsCommand.ExecuteAsync(null);

        await _routes.Received(1).UpdateDetails(Arg.Any<Route>(), edited);
        Assert.Equal("WCML South", _route.Name);
        Assert.Equal("wcml south", _route.SearchIndex);
    }

    [Fact]
    public async Task EditRouteDetails_CancelledDialog_SavesNothing()
    {
        var details = new RouteDetails { Name = LocalisedText.From((GameLanguage.English, "West Coast Main Line")) };
        _routes.GetDetails(_route.Model).Returns(details);
        _dialogs.Show(Arg.Any<EditRouteDetailsViewModel>()).Returns((RouteDetails?)null);

        await _page.EditRouteDetailsCommand.ExecuteAsync(null);

        await _routes.DidNotReceiveWithAnyArgs().UpdateDetails(default!, default!);
    }

    [Fact]
    public async Task EditRouteDetails_ShowsAFailedLoadWithoutOpeningTheDialog()
    {
        _routes.GetDetails(_route.Model).Returns(Task.FromException<RouteDetails>(new IOException("archive is locked")));

        await _page.EditRouteDetailsCommand.ExecuteAsync(null);

        Assert.Equal("archive is locked", _page.Loading.ErrorMessage);
        await _dialogs.DidNotReceiveWithAnyArgs().Show(Arg.Any<EditRouteDetailsViewModel>());
    }

    [Fact]
    public async Task ChangeRouteImage_SavesTheNewImageAndRereadsTheThumbnail()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47];
        var change = new RouteImageChange { Image = png };
        ShowImageDialogReturning(change);

        await _page.ChangeRouteImageCommand.ExecuteAsync(null);

        await _routes.Received(1).UpdateImage(_route.Model, png, Arg.Any<CancellationToken>());
        _images.Received(1).InvalidateRouteImage(_route.Model);
        _images.Received(1).GetRouteImage(_route.Model);
    }

    [Fact]
    public async Task ChangeRouteImage_RestoresTheOriginalImage()
    {
        ShowImageDialogReturning(RouteImageChange.RestoreOriginal);

        await _page.ChangeRouteImageCommand.ExecuteAsync(null);

        await _routes.Received(1).RestoreOriginalImage(_route.Model, Arg.Any<CancellationToken>());
        await _routes.DidNotReceiveWithAnyArgs().UpdateImage(default!, default!, default);
    }

    [Fact]
    public async Task ChangeRouteImage_CancelledDialog_ChangesNothing()
    {
        ShowImageDialogReturning(null);

        await _page.ChangeRouteImageCommand.ExecuteAsync(null);

        await _routes.DidNotReceiveWithAnyArgs().UpdateImage(default!, default!, default);
        await _routes.DidNotReceiveWithAnyArgs().RestoreOriginalImage(default!, default);
    }

    [Fact]
    public async Task ChangeRouteImage_IsUnavailableWhileThePageIsLoading()
    {
        var scenarios = new TaskCompletionSource<List<Scenario>>();
        _scenarios.GetScenarios(_route.Model, Arg.Any<CancellationToken>()).Returns(_ => scenarios.Task.Result);

        var activation = _page.Activate();

        await Wait.Until(() => _page.Loading.IsLoading);

        Assert.False(_page.ChangeRouteImageCommand.CanExecute(null));

        scenarios.SetResult([_first]);
        await activation;

        Assert.True(_page.ChangeRouteImageCommand.CanExecute(null));
    }

    private void ShowImageDialogReturning(RouteImageChange? change)
    {
        var dialog = new ChangeRouteImageViewModel(
            _route,
            _routes,
            Substitute.For<IRouteImageEncoder>(),
            Substitute.For<IStoragePickerService>(),
            _clipboard);
        _dialogs.Create<ChangeRouteImageViewModel>(_route).Returns(dialog);
        _dialogs.Show(dialog).Returns(change);
    }

    [Fact]
    public async Task CheckAssets_OpensTheAssetCheckForThisRoute()
    {
        var dialog = new CheckAssetsViewModel(
            _route.Model,
            Substitute.For<IRouteAssetCheckService>(),
            _clipboard,
            _launcher,
            _dialogs);
        _dialogs.Create<CheckAssetsViewModel>(_route.Model).Returns(dialog);

        await _page.CheckAssetsCommand.ExecuteAsync(null);

        await _dialogs.Received(1).Show(dialog);
    }
}
