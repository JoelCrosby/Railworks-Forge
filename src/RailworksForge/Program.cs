using Avalonia;
using System;
using System.Threading.Tasks;

using RailworksForge.Core.Config;
using RailworksForge.Services;

using Serilog;

using Velopack;

namespace RailworksForge;

internal sealed class Program
{
    // Matches railworks-forge.desktop, so docks and bars can find the app's name and icon from its windows.
    private const string LinuxAppId = "railworks-forge";

    [STAThread]
    public static void Main(string[] args)
    {
        var reportPath = CrashHandler.GetReportPath(args);

        // Applying an update closes every running copy of the app, which would lose unsaved edits in another window.
        var canApplyUpdate = reportPath is null && !RunningCopies.IsAnotherRunning();

        // Must come before anything else: the installer runs the app with arguments that make this call exit.
        var updateFailure = TryRunVelopack(canApplyUpdate);

        if (reportPath is not null)
        {
            CrashHandler.ShowReport(reportPath, Configure<CrashReportApp>());

            return;
        }

        try
        {
            Log.Logger = new LoggerConfiguration()
                .WriteTo.Console()
                .WriteTo.File($"{new AppDirectories().Logs}/railworks-forge-.log", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            if (updateFailure is not null)
            {
                Log.Warning(updateFailure, "Could not install the downloaded update");
            }

            TaskScheduler.UnobservedTaskException += HandleUnobservedTaskExceptions;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomainOnUnhandledException;

            Configure<App>().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception e)
        {
            Log.Fatal(e, "Railworks Forge stopped unexpectedly");
            CrashHandler.Report(e);
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    // Antivirus can stop the updater from starting. The installed version still works, so the app carries on with it.
    private static Exception? TryRunVelopack(bool canApplyUpdate)
    {
        try
        {
            VelopackApp.Build().SetAutoApplyOnStartup(canApplyUpdate).Run();

            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    // Used by the XAML previewer, which looks it up by name.
    private static AppBuilder BuildAvaloniaApp() => Configure<App>();

    private static AppBuilder Configure<TApp>() where TApp : Application, new()
        => AppBuilder.Configure<TApp>()
            .WithInterFont()
            .With(new X11PlatformOptions
            {
                WmClass = LinuxAppId,
                RenderingMode = [X11RenderingMode.Vulkan, X11RenderingMode.Glx, X11RenderingMode.Software],
            })
            .With(new WaylandPlatformOptions { AppId = LinuxAppId })
            .LogToTrace()
            .UsePlatformDetect()
            .UseWaylandWithFallback();

    private static void HandleUnobservedTaskExceptions(object? _, UnobservedTaskExceptionEventArgs args)
    {
        args.SetObserved();

        args.Exception.Handle(ex =>
        {
            Log.Error(ex, "Unobserved task exception");
            return true;
        });
    }

    private static void CurrentDomainOnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            Log.Fatal(ex, "Unhandled exception");
            CrashHandler.Report(ex);
        }
        else
        {
            Log.Error("Unhandled exception of type {ExceptionType}", e.ExceptionObject.GetType());
        }
    }
}
