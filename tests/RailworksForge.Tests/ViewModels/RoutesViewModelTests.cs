using NSubstitute;

using RailworksForge.Core.Content;
using RailworksForge.Core.Routes;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

public class RoutesViewModelTests
{
    private readonly IRouteService _routes = Substitute.For<IRouteService>();
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();
    private readonly ILauncherService _launcher = Substitute.For<ILauncherService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IRecentRoutesService _recentRoutes = Substitute.For<IRecentRoutesService>();
    private readonly IImageService _images = Substitute.For<IImageService>();
    private readonly IContentOriginService _origins = Fakes.ContentOrigins();
    private readonly IRouteActionsService _actions = Substitute.For<IRouteActionsService>();
    private readonly RoutesViewModel _page;

    public RoutesViewModelTests()
    {
        _routes.GetRoutes().Returns([TestData.Route("West Coast Main Line"), TestData.Route("Settle Carlisle")]);

        _page = new RoutesViewModel(
            _routes,
            _navigation,
            _images,
            _launcher,
            _clipboard,
            Fakes.ImmediateDispatcher(),
            _recentRoutes,
            _origins,
            _actions);
    }

    [Fact]
    public async Task Activate_CountsRoutesBySource()
    {
        _origins.ForRoute(Arg.Is<Route>(route => route.Name == "Settle Carlisle"))
            .Returns(ContentOrigin.FromDlc(new SteamAddOn(65255, "Settle to Carlisle")));

        await _page.Activate();

        Assert.Equal(1, _page.DlcCount);
        Assert.Equal(0, _page.WorkshopCount);
        Assert.Equal(1, _page.OtherCount);
        Assert.True(_page.HasRouteSources);
    }

    [Fact]
    public async Task ShowSource_FiltersTheRoutes()
    {
        _origins.ForRoute(Arg.Is<Route>(route => route.Name == "Settle Carlisle"))
            .Returns(ContentOrigin.FromDlc(new SteamAddOn(65255, "Settle to Carlisle")));
        await _page.Activate();

        _page.ShowSourceCommand.Execute(SourceFilter.Dlc);

        Assert.Equal("Settle Carlisle", Assert.Single(_page.Routes).Name);

        _page.ShowSourceCommand.Execute(SourceFilter.All);

        Assert.Equal(2, _page.Routes.Count);
    }

    [Fact]
    public async Task ShowSource_KeepsFilteringAfterASortChangeAndAlongsideSearch()
    {
        _origins.ForRoute(Arg.Is<Route>(route => route.Name == "Settle Carlisle"))
            .Returns(ContentOrigin.FromDlc(new SteamAddOn(65255, "Settle to Carlisle")));
        await _page.Activate();

        _page.ShowSourceCommand.Execute(SourceFilter.Dlc);
        _page.SortOrder = RouteSortOrder.RecentlyOpened;

        Assert.Equal("Settle Carlisle", Assert.Single(_page.Routes).Name);

        _page.SearchTerm = "west";

        Assert.Empty(_page.Routes);

        _page.SearchTerm = null;

        Assert.Equal("Settle Carlisle", Assert.Single(_page.Routes).Name);
    }

    [Fact]
    public async Task InvalidatedRoutes_ClearTheSourceFilterWhenNoSourcesRemain()
    {
        _origins.ForRoute(Arg.Is<Route>(route => route.Name == "Settle Carlisle"))
            .Returns(ContentOrigin.FromDlc(new SteamAddOn(65255, "Settle to Carlisle")));
        await _page.Activate();
        _page.ShowSourceCommand.Execute(SourceFilter.Dlc);
        _routes.GetRoutes().Returns([TestData.Route("Newly Installed"), TestData.Route("West Coast Main Line")]);

        _routes.RoutesInvalidated += Raise.Event<Action>();

        await Wait.Until(() => _page.Routes.Count == 2, "routes to reload unfiltered");
        Assert.Equal(SourceFilter.All, _page.Source);
        Assert.False(_page.HasRouteSources);
    }

    [Fact]
    public async Task Activate_HasNoRouteSourcesWhenNoneAreKnown()
    {
        await _page.Activate();

        Assert.False(_page.HasRouteSources);
    }

    [Fact]
    public async Task Activate_ListsTheRoutes()
    {
        await _page.Activate();

        Assert.Equal(["Settle Carlisle", "West Coast Main Line"], _page.Routes.Select(route => route.Name));
        Assert.Equal(2, _page.RouteCount);
        Assert.False(_page.IsLoading);
    }

    [Fact]
    public async Task ActivatingAgain_KeepsTheLoadedRoutes()
    {
        await _page.Activate();
        _page.Deactivate();

        await _page.Activate();

        await _routes.Received(1).GetRoutes();
    }

    [Fact]
    public async Task ActivatingAgain_ResumesLoadingTheMissingImages()
    {
        await _page.Activate();
        await Wait.Until(() => ImageReads() == 2, "the first image reads");
        _page.Deactivate();

        await _page.Activate();

        await Wait.Until(() => ImageReads() == 4, "the images to be read again");
    }

    // Reads already in progress finish, but no route waiting for its turn is read after the page is left.
    [Fact]
    public async Task Deactivate_StopsLoadingImages()
    {
        using var release = new ManualResetEventSlim();
        var routes = Enumerable.Range(1, 20).Select(index => TestData.Route($"Route {index}")).ToList();
        _routes.GetRoutes().Returns(routes);
        _images.GetRouteImage(Arg.Any<Route>()).Returns(_ =>
        {
            release.Wait(TimeSpan.FromSeconds(5));

            return null;
        });
        await _page.Activate();
        await Wait.Until(() => ImageReads() > 0, "an image read to start");

        _page.Deactivate();
        release.Set();
        await Task.Delay(200);

        Assert.InRange(ImageReads(), 1, 8);
    }

    [Fact]
    public async Task ActivatingAfterAnInterruptedLoad_LoadsAgain()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<List<Route>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _routes.GetRoutes().Returns(
            _ =>
            {
                entered.SetResult();

                return release.Task;
            },
            _ => Task.FromResult(new List<Route> { TestData.Route() }));
        var interrupted = _page.Activate();
        await entered.Task;
        _page.Deactivate();
        release.SetResult([]);
        await interrupted;

        await _page.Activate();

        Assert.Single(_page.Routes);
    }

    [Fact]
    public async Task InvalidatedRoutes_ReloadWhileShown()
    {
        await _page.Activate();
        _routes.GetRoutes().Returns([TestData.Route("Newly Installed")]);

        _routes.RoutesInvalidated += Raise.Event<Action>();

        await Wait.Until(() => _page.RouteCount == 1, "routes to reload");
        Assert.Equal("Newly Installed", _page.Routes[0].Name);
    }

    [Fact]
    public async Task InvalidatedRoutes_ReloadOnTheNextVisitWhenHidden()
    {
        await _page.Activate();
        _page.Deactivate();
        _routes.GetRoutes().Returns([TestData.Route("Newly Installed")]);

        _routes.RoutesInvalidated += Raise.Event<Action>();

        await _routes.Received(1).GetRoutes();

        await _page.Activate();

        Assert.Equal("Newly Installed", Assert.Single(_page.Routes).Name);
    }

    [Fact]
    public async Task SearchTerm_FiltersRoutesByName()
    {
        await _page.Activate();

        _page.SearchTerm = "SETTLE";

        Assert.Equal("Settle Carlisle", Assert.Single(_page.Routes).Name);

        _page.SearchTerm = null;

        Assert.Equal(2, _page.Routes.Count);
    }

    [Fact]
    public void LayoutCommands_SwitchBetweenGridAndList()
    {
        Assert.True(_page.IsGridLayout);

        _page.ShowListCommand.Execute(null);

        Assert.True(_page.IsListLayout);
        Assert.False(_page.IsGridLayout);

        _page.ShowGridCommand.Execute(null);

        Assert.True(_page.IsGridLayout);
    }

    [Fact]
    public async Task RouteCommands_NeedASelectedRoute()
    {
        Assert.False(_page.OpenRouteCommand.CanExecute(null));
        Assert.False(_page.CopyRouteNameCommand.CanExecute(null));
        Assert.False(_page.OpenInExplorerCommand.CanExecute(null));
        Assert.False(_page.CopyRouteIdCommand.CanExecute(null));
        Assert.False(_page.CopyRouteFolderPathCommand.CanExecute(null));
        Assert.False(_page.EditRouteDetailsCommand.CanExecute(null));
        Assert.False(_page.ChangeRouteImageCommand.CanExecute(null));
        Assert.False(_page.ReplaceTrackCommand.CanExecute(null));
        Assert.False(_page.CheckAssetsCommand.CanExecute(null));

        await _page.Activate();
        _page.SelectedRoute = _page.Routes[0];

        Assert.True(_page.OpenRouteCommand.CanExecute(null));
        Assert.True(_page.CopyRouteNameCommand.CanExecute(null));
        Assert.True(_page.OpenInExplorerCommand.CanExecute(null));
        Assert.True(_page.CopyRouteIdCommand.CanExecute(null));
        Assert.True(_page.CopyRouteFolderPathCommand.CanExecute(null));
        Assert.True(_page.EditRouteDetailsCommand.CanExecute(null));
        Assert.True(_page.ChangeRouteImageCommand.CanExecute(null));
        Assert.True(_page.ReplaceTrackCommand.CanExecute(null));
        Assert.True(_page.CheckAssetsCommand.CanExecute(null));
    }

    [Fact]
    public async Task CopyRouteIdAndFolderPath_CopyTheSelectedRoutesDetails()
    {
        await _page.Activate();
        var route = _page.Routes[0];
        _page.SelectedRoute = route;

        await _page.CopyRouteIdCommand.ExecuteAsync(null);
        await _page.CopyRouteFolderPathCommand.ExecuteAsync(null);

        await _clipboard.Received(1).SetText(route.Id);
        await _clipboard.Received(1).SetText(route.DirectoryPath);
    }

    [Fact]
    public async Task SteamCommands_NeedARouteWithASteamPage()
    {
        _origins.ForRoute(Arg.Is<Route>(route => route.Name == "Settle Carlisle"))
            .Returns(ContentOrigin.FromDlc(new SteamAddOn(65255, "Settle to Carlisle")));
        await _page.Activate();

        _page.SelectedRoute = _page.Routes.First(route => route.Name == "West Coast Main Line");

        Assert.False(_page.SelectedRouteHasSteamPage);
        Assert.False(_page.CopySteamLinkCommand.CanExecute(null));
        Assert.False(_page.ViewOnSteamCommand.CanExecute(null));

        _page.SelectedRoute = _page.Routes.First(route => route.Name == "Settle Carlisle");
        await _page.CopySteamLinkCommand.ExecuteAsync(null);
        _page.ViewOnSteamCommand.Execute(null);

        Assert.True(_page.SelectedRouteHasSteamPage);
        await _clipboard.Received(1).SetText("https://store.steampowered.com/app/65255/");
        _launcher.Received(1).OpenUri("steam://store/65255");
    }

    [Fact]
    public async Task RouteTools_ActOnTheSelectedRouteThroughThePagesLoading()
    {
        await _page.Activate();
        var route = _page.Routes[0];
        _page.SelectedRoute = route;

        await _page.EditRouteDetailsCommand.ExecuteAsync(null);
        await _page.ChangeRouteImageCommand.ExecuteAsync(null);
        await _page.ReplaceTrackCommand.ExecuteAsync(null);
        await _page.CheckAssetsCommand.ExecuteAsync(null);

        await _actions.Received(1).EditDetails(route, _page.Loading);
        await _actions.Received(1).ChangeImage(route, _page.Loading);
        await _actions.Received(1).ReplaceTrack(route, _page.Loading);
        await _actions.Received(1).CheckAssets(route);
    }

    [Fact]
    public async Task EditRouteDetails_ResortsTheRoutesAfterARename()
    {
        await _page.Activate();
        var route = _page.Routes.First(candidate => candidate.Name == "West Coast Main Line");
        _page.SelectedRoute = route;
        _actions.EditDetails(route, _page.Loading).Returns(_ =>
        {
            route.Update(route.Model with { Name = "Anglo-Scottish" });

            return true;
        });

        await _page.EditRouteDetailsCommand.ExecuteAsync(null);

        Assert.Equal(["Anglo-Scottish", "Settle Carlisle"], _page.Routes.Select(candidate => candidate.Name));
    }

    [Fact]
    public async Task RouteTools_AreUnavailableWhileThePageIsLoading()
    {
        var routes = new TaskCompletionSource<List<Route>>();
        await _page.Activate();
        _page.SelectedRoute = _page.Routes[0];
        _routes.GetRoutes().Returns(routes.Task);

        _routes.RoutesInvalidated += Raise.Event<Action>();
        await Wait.Until(() => _page.Loading.IsLoading, "routes to start reloading");

        Assert.False(_page.EditRouteDetailsCommand.CanExecute(null));
        Assert.False(_page.ChangeRouteImageCommand.CanExecute(null));

        routes.SetResult([TestData.Route()]);
        await Wait.Until(() => _page.Loading.IsIdle, "routes to reload");

        Assert.True(_page.EditRouteDetailsCommand.CanExecute(null));
    }

    [Fact]
    public async Task RouteCommands_ActOnTheSelectedRoute()
    {
        await _page.Activate();
        var route = _page.Routes.First(candidate => candidate.Name == "Settle Carlisle");
        _page.SelectedRoute = route;

        _page.OpenRouteCommand.Execute(null);
        await _page.CopyRouteNameCommand.ExecuteAsync(null);
        _page.OpenInExplorerCommand.Execute(null);

        _navigation.Received(1).ShowRoute(route);
        _recentRoutes.Received(1).Record(route.Id);
        await _clipboard.Received(1).SetText("Settle Carlisle");
        _launcher.Received(1).OpenDirectory(route.DirectoryPath);
    }

    [Fact]
    public async Task RecentlyOpenedRoutes_AreListedMostRecentFirst()
    {
        _recentRoutes.GetRecentRouteIds().Returns(["West Coast Main Line", "Settle Carlisle"]);

        await _page.Activate();

        Assert.True(_page.HasRecentRoutes);
        Assert.Equal(["West Coast Main Line", "Settle Carlisle"], _page.RecentRoutes.Select(route => route.Name));
    }

    [Fact]
    public async Task SortingByRecentlyOpened_PutsRecentRoutesFirst()
    {
        _recentRoutes.GetRecentRouteIds().Returns(["West Coast Main Line"]);
        await _page.Activate();

        _page.SortOrder = RouteSortOrder.RecentlyOpened;

        Assert.Equal(["West Coast Main Line", "Settle Carlisle"], _page.Routes.Select(route => route.Name));
    }

    [Fact]
    public async Task OpeningARoute_SortedByName_KeepsTheRouteListAndRefreshesTheRecentRow()
    {
        await _page.Activate();
        var route = _page.Routes.First(candidate => candidate.Name == "West Coast Main Line");
        var resets = 0;
        _page.Routes.CollectionChanged += (_, _) => resets++;
        _recentRoutes.GetRecentRouteIds().Returns([route.Id]);
        _page.SelectedRoute = route;

        _page.OpenRouteCommand.Execute(null);

        Assert.Equal(0, resets);
        Assert.Same(route, Assert.Single(_page.RecentRoutes));
    }

    [Fact]
    public async Task OpeningARoute_SortedByRecentlyOpened_MovesItToTheFront()
    {
        await _page.Activate();
        _page.SortOrder = RouteSortOrder.RecentlyOpened;
        var route = _page.Routes.First(candidate => candidate.Name == "West Coast Main Line");
        _recentRoutes.GetRecentRouteIds().Returns([route.Id]);
        _page.SelectedRoute = route;

        _page.OpenRouteCommand.Execute(null);

        Assert.Same(route, _page.Routes[0]);
    }

    [Fact]
    public async Task DuplicateRecentRouteIds_AreListedOnce()
    {
        _recentRoutes.GetRecentRouteIds().Returns(["Settle Carlisle", "West Coast Main Line", "Settle Carlisle"]);

        await _page.Activate();
        _page.SortOrder = RouteSortOrder.RecentlyOpened;

        Assert.Equal(["Settle Carlisle", "West Coast Main Line"], _page.RecentRoutes.Select(route => route.Name));
        Assert.Equal(["Settle Carlisle", "West Coast Main Line"], _page.Routes.Select(route => route.Name));
    }

    [Fact]
    public void SortIndex_IgnoresIndexesThatAreNotASortOrder()
    {
        _page.SortIndex = (int)RouteSortOrder.RecentlyOpened;

        _page.SortIndex = -1;

        Assert.Equal(RouteSortOrder.RecentlyOpened, _page.SortOrder);
    }

    private int ImageReads()
    {
        return _images.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(IImageService.GetRouteImage));
    }
}
