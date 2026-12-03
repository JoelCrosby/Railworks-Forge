using System;
using System.Diagnostics;
using System.IO;

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;

using Serilog;

namespace RailworksForge.Services;

public class AppLifetimeService(IUpdateService updates) : IAppLifetimeService
{
    public void Restart()
    {
        if (TryInstallUpdate())
        {
            Shutdown();

            return;
        }

        if (Environment.ProcessPath is not {} processPath)
        {
            return;
        }

        var startInfo = new ProcessStartInfo(processPath) { UseShellExecute = false };
        var isDotnetHost = Path.GetFileNameWithoutExtension(processPath) == "dotnet";

        if (isDotnetHost)
        {
            startInfo.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
        }

        Process.Start(startInfo);

        Shutdown();
    }

    public void Shutdown()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    // The updater starts the app again itself. Starting it here instead would leave the update waiting, because the new
    // process would find this one still running.
    private bool TryInstallUpdate()
    {
        try
        {
            var canInstall = updates.HasDownloadedUpdate && !updates.IsAnotherCopyRunning;

            if (canInstall)
            {
                updates.InstallAfterExit();
            }

            return canInstall;
        }
        catch (Exception exception)
        {
            Log.Warning(exception, "Could not install the update while restarting");

            return false;
        }
    }
}
