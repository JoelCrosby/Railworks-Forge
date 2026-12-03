using System;
using System.Threading.Tasks;

using RailworksForge.Core.Config;
using RailworksForge.Core.Diagnostics;
using RailworksForge.Core.Scenarios;
using RailworksForge.Services;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public class MainWindowViewModel(
    INavigationService navigation,
    NavigationBarViewModel navigationBar,
    StatusBarViewModel statusBar,
    UpdateViewModel update,
    ToolsActivity tools,
    IGameDirectoryService gameDirectory,
    IScenarioDatabaseService scenarioDatabase,
    IDialogService dialogs) : ViewModelBase
{
    public INavigationService Navigation { get; } = navigation;

    public NavigationBarViewModel NavigationBar { get; } = navigationBar;

    public StatusBarViewModel StatusBar { get; } = statusBar;

    public UpdateViewModel Update { get; } = update;

    public LoadingOperation ToolsLoading => tools.Loading;

    public ProgressIndicatorViewModel ProgressIndicator => tools.Progress;

    public void Start()
    {
        LoadingOperation.UnobservedFailure += Loading.ShowFailure;
        LoadingOperation.DetailsRequested += ShowErrorDetails;
        gameDirectory.Applied += StartNavigation;
        StatusBar.BackgroundTask = Loading;

        StartNavigation();

        _ = Update.Check();
    }

    private void ShowErrorDetails(Exception exception)
    {
        var report = CrashReports.Create(exception, AppInfo.Version);
        var dialog = dialogs.Create<ErrorReportViewModel>(report);

        _ = dialogs.Show(dialog);
    }

    private void StartNavigation()
    {
        if (!gameDirectory.IsCurrentValid)
        {
            Navigation.ShowSettings();

            return;
        }

        Navigation.ShowRoutes();

        _ = Loading.RunAsync(Strings.loading_scenario_information.CurrentValue, async token =>
        {
            await scenarioDatabase.Start(token);

            return true;
        }, _ => { });
    }
}
