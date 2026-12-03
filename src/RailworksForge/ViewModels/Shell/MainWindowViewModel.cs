using System;

using RailworksForge.Core.Config;
using RailworksForge.Core.Diagnostics;
using RailworksForge.Services;

namespace RailworksForge.ViewModels;

public class MainWindowViewModel(
    INavigationService navigation,
    NavigationBarViewModel navigationBar,
    StatusBarViewModel statusBar,
    UpdateViewModel update,
    ToolsActivity tools,
    IGameDirectoryService gameDirectory,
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

        _ = StatusBar.ScenarioProgress.Load();
    }
}
