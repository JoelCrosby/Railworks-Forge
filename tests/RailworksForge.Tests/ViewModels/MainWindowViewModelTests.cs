using NSubstitute;

using RailworksForge.Core.Config;
using RailworksForge.Core.Diagnostics;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Serialization;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class MainWindowViewModelTests
{
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();
    private readonly IGameDirectoryService _gameDirectory = Substitute.For<IGameDirectoryService>();
    private readonly IScenarioDatabaseService _scenarioDatabase = Fakes.ScenarioDatabase();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly IUpdateService _updates = Substitute.For<IUpdateService>();
    private readonly ToolsActivity _tools = new();
    private readonly MainWindowViewModel _mainWindow;

    public MainWindowViewModelTests()
    {
        var picker = Substitute.For<IStoragePickerService>();
        var serz = Substitute.For<ISerzFileService>();
        var packages = Substitute.For<IPackageInstallService>();
        var toolsMenu = new ToolsMenuViewModel(_tools, picker, serz, packages, Substitute.For<IDialogService>());
        var navigationBar = new NavigationBarViewModel(_navigation, toolsMenu, Substitute.For<IDialogService>());
        var progress = new ScenarioProgressViewModel(_scenarioDatabase, Fakes.ImmediateDispatcher());
        var statusBar = new StatusBarViewModel(_navigation, progress);

        var lifetime = Substitute.For<IAppLifetimeService>();
        var work = Substitute.For<IBackgroundWork>();
        var update = new UpdateViewModel(_updates, lifetime, _navigation, work, _dialogs);

        _mainWindow = new MainWindowViewModel(
            _navigation,
            navigationBar,
            statusBar,
            update,
            _tools,
            _gameDirectory,
            _dialogs);
    }

    [Fact]
    public void Start_WithoutAValidGameDirectory_OpensSettings()
    {
        _gameDirectory.IsCurrentValid.Returns(false);

        _mainWindow.Start();

        _navigation.Received(1).ShowSettings();
        _navigation.DidNotReceive().ShowRoutes();
        _scenarioDatabase.DidNotReceive().Load(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Start_WithAValidGameDirectory_ShowsRoutesAndLoadsScenarioDatabase()
    {
        _gameDirectory.IsCurrentValid.Returns(true);

        _mainWindow.Start();

        _navigation.Received(1).ShowRoutes();
        await Wait.Until(HasLoadedScenarioDatabase, "the scenario database to load");
        await _scenarioDatabase.Received(1).Load(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ChoosingTheFirstGameDirectory_ShowsRoutesWithoutARestart()
    {
        _gameDirectory.IsCurrentValid.Returns(false);
        _mainWindow.Start();
        _gameDirectory.IsCurrentValid.Returns(true);

        _gameDirectory.Applied += Raise.Event<Action>();

        _navigation.Received(1).ShowRoutes();
    }

    [Fact]
    public void ViewingDetails_OfAScenarioProgressFailure_OpensItsReport()
    {
        _gameDirectory.IsCurrentValid.Returns(false);
        _mainWindow.Start();
        Fakes.SetStatus(_scenarioDatabase, new ScenarioProgressStatus
        {
            State = ScenarioProgressState.Failed,
            Exception = new IOException("Database locked"),
        });

        _mainWindow.StatusBar.ScenarioProgress.ShowDetailsCommand.Execute(null);

        _dialogs.Received(1).Create<ErrorReportViewModel>(Arg.Is<object[]>(arguments => arguments[0] is CrashReport));
        Assert.False(_mainWindow.Loading.HasError);
    }

    [Fact]
    public void ViewingDetails_OfAnUnobservedFailure_OpensItsReport()
    {
        _gameDirectory.IsCurrentValid.Returns(false);
        _mainWindow.Start();
        LoadingOperation.ReportUnobservedFailure(new LoadingFailure("Saving: Disk full", new IOException("Disk full")));

        _mainWindow.Loading.ShowDetailsCommand.Execute(null);

        _dialogs.Received(1).Create<ErrorReportViewModel>(Arg.Is<object[]>(arguments => arguments[0] is CrashReport));
    }

    [Fact]
    public void UnobservedFailure_AfterStart_IsShownOnTheMainWindow()
    {
        _gameDirectory.IsCurrentValid.Returns(false);
        _mainWindow.Start();

        LoadingOperation.ReportUnobservedFailure(new LoadingFailure("Saving: Disk full"));

        Assert.Equal("Saving: Disk full", _mainWindow.Loading.ErrorMessage);
    }

    [Fact]
    public async Task Start_ChecksForUpdates()
    {
        _mainWindow.Start();

        await Wait.Until(() => _updates.ReceivedCalls().Any(), "the update check to start");
    }

    [Fact]
    public void ToolsState_IsSharedWithTheToolsMenu()
    {
        Assert.Same(_tools.Loading, _mainWindow.ToolsLoading);
        Assert.Same(_tools.Progress, _mainWindow.ProgressIndicator);
    }

    private bool HasLoadedScenarioDatabase()
    {
        var calls = _scenarioDatabase.ReceivedCalls();

        return calls.Any(call => call.GetMethodInfo().Name is nameof(IScenarioDatabaseService.Load));
    }
}
