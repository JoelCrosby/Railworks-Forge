using NSubstitute;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Content;
using RailworksForge.Core.ContentReports;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class RouteDetailViewModelTests
{
    private static readonly ScenarioProgressStatus Loaded = new()
    {
        State = ScenarioProgressState.Loaded,
        HasProgress = true,
    };

    private readonly RouteViewModel _route = new(TestData.Route());
    private readonly IScenarioService _scenarios = Substitute.For<IScenarioService>();
    private readonly IScenarioContentService _content = Substitute.For<IScenarioContentService>();
    private readonly IRouteActionsService _actions = Substitute.For<IRouteActionsService>();
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();
    private readonly ILauncherService _launcher = Substitute.For<ILauncherService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IContentOriginService _origins = Fakes.ContentOrigins();
    private readonly IImageService _images = Substitute.For<IImageService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly Scenario _first = TestData.Scenario("1A01 Euston - Glasgow");
    private readonly Scenario _second = TestData.Scenario("1S96 Willesden - Shieldmuir");
    private readonly IScenarioDatabaseService _database = Fakes.ScenarioDatabase(Loaded);
    private readonly RouteDetailViewModel _page;

    public RouteDetailViewModelTests()
    {
        _scenarios.GetScenarios(_route.Model, Arg.Any<CancellationToken>()).Returns([_first, _second]);
        _content.CheckRequiredContent(default!, default).ReturnsForAnyArgs([]);
        _content.CheckAllContent(default!, default!, default).ReturnsForAnyArgs([]);

        _page = new RouteDetailViewModel(
            _route,
            _scenarios,
            _content,
            _actions,
            _origins,
            _images,
            _navigation,
            _launcher,
            _clipboard,
            _dialogs,
            Fakes.ImmediateDispatcher(),
            new ScenarioProgressViewModel(_database, Fakes.ImmediateDispatcher()));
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
    public async Task CompletionFilters_NeedScenarioProgress()
    {
        await _page.Activate();
        _page.ShowCompletionCommand.Execute(CompletionFilter.Completed);

        Fakes.SetStatus(_database, new ScenarioProgressStatus { State = ScenarioProgressState.Failed });

        Assert.Equal(CompletionFilter.All, _page.Completion);
        Assert.Equal(2, _page.Scenarios.Count);
        Assert.True(_page.ShowCompletionCommand.CanExecute(CompletionFilter.All));
        Assert.False(_page.ShowCompletionCommand.CanExecute(CompletionFilter.Completed));
        Assert.False(_page.ShowCompletionCommand.CanExecute(CompletionFilter.NotCompleted));

        Fakes.SetStatus(_database, Loaded);

        Assert.True(_page.ShowCompletionCommand.CanExecute(CompletionFilter.Completed));
    }

    [Fact]
    public async Task CompletionFilter_IsKeptWhenAnUpdateFailsButEarlierProgressRemains()
    {
        await _page.Activate();
        _page.ShowCompletionCommand.Execute(CompletionFilter.NotCompleted);

        Fakes.SetStatus(_database, Loaded with { State = ScenarioProgressState.Failed });

        Assert.Equal(CompletionFilter.NotCompleted, _page.Completion);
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
    public async Task DuplicateScenario_AddsAndSelectsTheCopy()
    {
        var copy = TestData.Scenario("1A01 Euston - Glasgow (copy)") with { Id = "copy-id" };
        var dialogs = new List<DuplicateScenarioViewModel>();
        _dialogs.Show(Arg.Do<DuplicateScenarioViewModel>(dialogs.Add)).Returns("1A01 Euston - Glasgow (copy)");
        _scenarios.Duplicate(_first, "1A01 Euston - Glasgow (copy)", Arg.Any<CancellationToken>()).Returns(copy);
        await _page.Activate();
        _page.SelectedScenario = _page.Scenarios[0];

        await _page.DuplicateScenarioCommand.ExecuteAsync(null);

        var defaultName = string.Format(Strings.duplicate_scenario_default_name.CurrentValue, _first.Name);
        var dialog = Assert.Single(dialogs);

        Assert.Equal(defaultName, dialog.Name);
        Assert.Equal([_first, copy, _second], _page.Scenarios.Select(row => row.Scenario));
        Assert.Same(copy, _page.SelectedScenario?.Scenario);
        Assert.Equal(3, _page.ScenarioCount);
    }

    [Fact]
    public async Task DuplicateScenario_HiddenByTheFilters_ClearsThemToShowTheCopy()
    {
        var copy = TestData.Scenario("1A01 Euston - Glasgow (copy)") with { Id = "copy-id" };
        _dialogs.Show(Arg.Any<DuplicateScenarioViewModel>()).Returns(copy.Name);
        _scenarios.Duplicate(_first, copy.Name, Arg.Any<CancellationToken>()).Returns(copy);
        await _page.Activate();
        _page.SelectedScenario = _page.Scenarios[0];
        _page.SearchTerm = "Shieldmuir";

        await _page.DuplicateScenarioCommand.ExecuteAsync(null);

        Assert.Null(_page.SearchTerm);
        Assert.Contains(_page.Scenarios, row => row.Scenario == copy);
        Assert.Same(copy, _page.SelectedScenario?.Scenario);
    }

    [Fact]
    public async Task DuplicateScenario_Dismissed_CopiesNothing()
    {
        _dialogs.Show(Arg.Any<DuplicateScenarioViewModel>()).Returns((string?)null);
        await _page.Activate();
        _page.SelectedScenario = _page.Scenarios[0];

        await _page.DuplicateScenarioCommand.ExecuteAsync(null);

        await _scenarios.DidNotReceiveWithAnyArgs().Duplicate(default!, default!, default);
    }

    [Fact]
    public void ViewOnSteam_OpensTheRoutesStorePage()
    {
        var origin = ContentOrigin.FromDlc(new SteamAddOn(65255, "Settle to Carlisle"));
        var dlcRoute = new RouteViewModel(TestData.Route(), origin);
        var page = new RouteDetailViewModel(
            dlcRoute,
            _scenarios,
            _content,
            _actions,
            _origins,
            Substitute.For<IImageService>(),
            _navigation,
            _launcher,
            _clipboard,
            _dialogs,
            Fakes.ImmediateDispatcher(),
            new ScenarioProgressViewModel(_database, Fakes.ImmediateDispatcher()));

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

    [Fact]
    public async Task RouteTools_ActOnThisRouteThroughThePagesLoading()
    {
        await _page.ReplaceTrackCommand.ExecuteAsync(null);
        await _page.EditRouteDetailsCommand.ExecuteAsync(null);
        await _page.ChangeRouteImageCommand.ExecuteAsync(null);
        await _page.CheckAssetsCommand.ExecuteAsync(null);

        await _actions.Received(1).ReplaceTrack(_route, _page.Loading);
        await _actions.Received(1).EditDetails(_route, _page.Loading);
        await _actions.Received(1).ChangeImage(_route, _page.Loading);
        await _actions.Received(1).CheckAssets(_route);
    }

    [Fact]
    public async Task Activate_MarksScenariosMissingTheirRequiredContent()
    {
        var missing = MissingProduct(_first, ScenarioContentCheck.Required);

        _content.CheckRequiredContent(default!, default).ReturnsForAnyArgs([missing]);

        await ActivateAndCheckRequiredContent();

        Assert.True(_page.Scenarios[0].HasMissingContent);
        Assert.False(_page.Scenarios[1].HasMissingContent);
        Assert.Equal(1, _page.MissingContentCount);
        Assert.False(_page.ShowsAllContentInstalled);
    }

    [Fact]
    public async Task CheckAllContent_UpdatesEachScenarioAsItIsChecked()
    {
        var reported = new List<int>();
        _content
            .CheckAllContent(default!, default!, default)
            .ReturnsForAnyArgs(call =>
            {
                var progress = call.Arg<IProgress<ScenarioContentProgress>>();

                progress.Report(Progress(1, Complete(_first)));
                reported.Add(_page.ContentCheckCompleted);
                progress.Report(Progress(2, MissingProduct(_second, ScenarioContentCheck.Full)));

                return Task.FromResult(new List<ScenarioContentStatus>());
            });
        await ActivateAndCheckRequiredContent();

        await _page.CheckAllContentCommand.ExecuteAsync(null);

        Assert.Equal([1], reported);
        Assert.Equal(2, _page.ContentCheckCompleted);
        Assert.Equal(2, _page.ContentCheckTotal);
        Assert.Equal(1, _page.MissingContentCount);
        Assert.True(_page.Scenarios[1].HasMissingContent);
        Assert.True(_page.HasCheckedAllContent);
    }

    [Fact]
    public async Task CheckAllContent_WithNothingMissing_ShowsAllContentInstalled()
    {
        var missing = MissingProduct(_first, ScenarioContentCheck.Required);

        _content.CheckRequiredContent(default!, default).ReturnsForAnyArgs([missing]);
        _content
            .CheckAllContent(default!, default!, default)
            .ReturnsForAnyArgs(call =>
            {
                call.Arg<IProgress<ScenarioContentProgress>>().Report(Progress(1, Complete(_first)));

                return Task.FromResult(new List<ScenarioContentStatus>());
            });
        await ActivateAndCheckRequiredContent();

        await _page.CheckAllContentCommand.ExecuteAsync(null);

        Assert.Equal(0, _page.MissingContentCount);
        Assert.True(_page.ShowsAllContentInstalled);
    }

    [Fact]
    public async Task CheckRequiredContent_KeepsTheFullChecksResults()
    {
        _content
            .CheckAllContent(default!, default!, default)
            .ReturnsForAnyArgs(call =>
            {
                call.Arg<IProgress<ScenarioContentProgress>>().Report(Progress(1, Complete(_first)));

                return Task.FromResult(new List<ScenarioContentStatus>());
            });
        await ActivateAndCheckRequiredContent();
        await _page.CheckAllContentCommand.ExecuteAsync(null);
        var missing = MissingProduct(_first, ScenarioContentCheck.Required);

        _content.CheckRequiredContent(default!, default).ReturnsForAnyArgs([missing]);

        await _page.CheckRequiredContentCommand.ExecuteAsync(null);

        Assert.Equal(ScenarioContentCheck.Full, _page.Scenarios[0].ContentStatus!.Check);
        Assert.False(_page.Scenarios[0].HasMissingContent);
    }

    [Fact]
    public async Task MissingContentFilter_ShowsOnlyScenariosMissingContent()
    {
        var missing = MissingProduct(_second, ScenarioContentCheck.Required);

        _content.CheckRequiredContent(default!, default).ReturnsForAnyArgs([missing]);
        await ActivateAndCheckRequiredContent();

        _page.ToggleMissingContentCommand.Execute(null);

        Assert.Same(_second, Assert.Single(_page.Scenarios).Scenario);
    }

    [Fact]
    public async Task Deactivate_StopsTheFullCheck()
    {
        var (check, cancelled) = await StartFullCheckThatWaits();

        _page.Deactivate();

        await cancelled.WaitAsync(TimeSpan.FromSeconds(5));
        await check;
        Assert.False(_page.HasCheckedAllContent);
    }

    [Fact]
    public async Task ReloadingTheScenarios_StopsTheFullCheck()
    {
        var (check, cancelled) = await StartFullCheckThatWaits();
        _actions.ReplaceVehicle(_route, Arg.Any<IReadOnlyList<Scenario>>(), _page.Loading).Returns(
            new VehicleReplacementOutcome(1, null));

        await _page.ReplaceVehicleCommand.ExecuteAsync(null);

        await cancelled.WaitAsync(TimeSpan.FromSeconds(5));
        await check;
        Assert.False(_page.HasCheckedAllContent);
    }

    [Fact]
    public async Task DuplicateScenario_StopsTheFullCheck()
    {
        var copy = TestData.Scenario("1A01 Euston - Glasgow (copy)") with { Id = "copy-id" };
        _dialogs.Show(Arg.Any<DuplicateScenarioViewModel>()).Returns(copy.Name);
        _scenarios.Duplicate(_first, copy.Name, Arg.Any<CancellationToken>()).Returns(copy);
        var (check, cancelled) = await StartFullCheckThatWaits();
        _page.SelectedScenario = _page.Scenarios[0];

        await _page.DuplicateScenarioCommand.ExecuteAsync(null);

        await cancelled.WaitAsync(TimeSpan.FromSeconds(5));
        await check;
        Assert.False(_page.HasCheckedAllContent);
    }

    [Fact]
    public async Task CheckAllContent_WithAScenarioThatCouldNotBeChecked_DoesNotShowAllContentInstalled()
    {
        _content
            .CheckAllContent(default!, default!, default)
            .ReturnsForAnyArgs(call =>
            {
                var failed = new ScenarioContentStatus
                {
                    ScenarioId = _second.Id,
                    Check = ScenarioContentCheck.Full,
                    Error = "bad",
                };
                var progress = call.Arg<IProgress<ScenarioContentProgress>>();

                progress.Report(Progress(1, Complete(_first)));
                progress.Report(Progress(2, failed));

                return Task.FromResult(new List<ScenarioContentStatus>());
            });
        await ActivateAndCheckRequiredContent();

        await _page.CheckAllContentCommand.ExecuteAsync(null);

        Assert.Equal(0, _page.MissingContentCount);
        Assert.True(_page.HasCheckedAllContent);
        Assert.False(_page.ShowsAllContentInstalled);
    }

    private async Task<(Task Check, Task Cancelled)> StartFullCheckThatWaits()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource();
        _content
            .CheckAllContent(default!, default!, default)
            .ReturnsForAnyArgs(async call =>
            {
                var token = call.Arg<CancellationToken>();

                await using var registration = token.Register(cancelled.SetResult);
                started.SetResult();
                await Task.Delay(Timeout.Infinite, token);

                return new List<ScenarioContentStatus>();
            });
        await ActivateAndCheckRequiredContent();
        var check = _page.CheckAllContentCommand.ExecuteAsync(null);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        return (check, cancelled.Task);
    }

    private async Task ActivateAndCheckRequiredContent()
    {
        await _page.Activate();

        if (_page.CheckRequiredContentCommand.ExecutionTask is {} check)
        {
            await check;
        }
    }

    private static ScenarioContentProgress Progress(int completed, ScenarioContentStatus status)
    {
        return new ScenarioContentProgress { Completed = completed, Total = 2, Status = status };
    }

    private static ScenarioContentStatus Complete(Scenario scenario)
    {
        return new ScenarioContentStatus { ScenarioId = scenario.Id, Check = ScenarioContentCheck.Full };
    }

    private static ScenarioContentStatus MissingProduct(Scenario scenario, ScenarioContentCheck check)
    {
        return new ScenarioContentStatus
        {
            ScenarioId = scenario.Id,
            Check = check,
            MissingProducts =
            [
                new MissingContentProduct(
                    new ProductId { Provider = "JustTrains", Product = "Class20" },
                    ContentOrigin.None),
            ],
        };
    }

    [Fact]
    public async Task ReplaceVehicle_ReadsTheScenariosAgainAfterAChange()
    {
        await _page.Activate();
        _actions.ReplaceVehicle(_route, Arg.Any<IReadOnlyList<Scenario>>(), _page.Loading).Returns(
            new VehicleReplacementOutcome(1, null));

        await _page.ReplaceVehicleCommand.ExecuteAsync(null);

        await _actions.Received(1).ReplaceVehicle(
            _route,
            Arg.Is<IReadOnlyList<Scenario>>(scenarios => scenarios.SequenceEqual(new[] { _first, _second })),
            _page.Loading);
        _scenarios.Received(2).GetScenarios(_route.Model, Arg.Any<CancellationToken>());
        Assert.False(_page.Loading.HasError);
    }

    [Fact]
    public async Task ReplaceVehicle_ShowsTheScenariosThatCouldNotBeChanged()
    {
        await _page.Activate();
        _actions.ReplaceVehicle(_route, Arg.Any<IReadOnlyList<Scenario>>(), _page.Loading).Returns(
            new VehicleReplacementOutcome(0, "could not change"));

        await _page.ReplaceVehicleCommand.ExecuteAsync(null);

        _scenarios.Received(1).GetScenarios(_route.Model, Arg.Any<CancellationToken>());
        Assert.Equal("could not change", _page.Loading.ErrorMessage);
    }

    [Fact]
    public async Task ExportContentReport_OpensTheReportForTheWholeRoute()
    {
        ContentReportTarget? target = null;
        _dialogs
            .Create<ExportContentReportViewModel>(Arg.Any<object[]>())
            .Returns(call =>
            {
                target = (ContentReportTarget)call.Arg<object[]>()[0];

                return new ExportContentReportViewModel(
                    target,
                    Substitute.For<IContentReportService>(),
                    _clipboard,
                    Substitute.For<IStoragePickerService>());
            });

        await _page.ExportContentReportCommand.ExecuteAsync(null);

        Assert.Equal(new ContentReportTarget(_route.Model, null), target);
        await _dialogs.Received(1).Show(Arg.Any<ExportContentReportViewModel>());
    }
}
