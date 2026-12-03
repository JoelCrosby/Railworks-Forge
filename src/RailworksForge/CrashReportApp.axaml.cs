using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

using RailworksForge.Core.Config;
using RailworksForge.Core.Diagnostics;
using RailworksForge.Services;
using RailworksForge.ViewModels;
using RailworksForge.Views.Dialogs;

using Serilog;

namespace RailworksForge;

// Kept apart from App so that a failure in the app's own startup can't also stop its report from being shown.
public class CrashReportApp : Application
{
    public static CrashReport? Report { get; set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // A button that fails must not close the only window showing the error.
        Dispatcher.UIThread.UnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "The crash report window failed");
            args.Handled = true;
        };

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && Report is not null)
        {
            var viewModel = new ErrorReportViewModel(
                new ClipboardService(),
                new LauncherService(),
                new AppLifetimeService(new UpdateService()),
                new AppDirectories(),
                Report)
            {
                IsCrash = true,
            };

            var window = new ErrorReportDialog { DataContext = viewModel };

            viewModel.CloseRequested += _ => window.Close();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
