using Avalonia;
using System;
using System.Threading.Tasks;

using RailworksForge.Core.Config;

using Serilog;

namespace RailworksForge;

internal sealed class Program
{
    // Matches railworks-forge.desktop, so docks and bars can find the app's name and icon from its windows.
    private const string LinuxAppId = "railworks-forge";

    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            Log.Logger = new LoggerConfiguration()
                .WriteTo.Console()
                .WriteTo.File($"{new AppDirectories().Logs}/railworks-forge-.log", rollingInterval: RollingInterval.Day)
                .CreateLogger();

            TaskScheduler.UnobservedTaskException += HandleUnobservedTaskExceptions;
            AppDomain.CurrentDomain.UnhandledException += CurrentDomainOnUnhandledException;

            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        catch (Exception e)
        {
            Log.Fatal(e, "Something very bad happened");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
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
            Log.Error(ex, "Unhandled exception");
        }
        else
        {
            Log.Error("Unhandled exception of type {ExceptionType}", e.ExceptionObject.GetType());
        }
    }
}
