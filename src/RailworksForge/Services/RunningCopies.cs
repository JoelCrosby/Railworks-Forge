using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;

namespace RailworksForge.Services;

public static class RunningCopies
{
    public static bool IsAnotherRunning()
    {
        try
        {
            return FindAnother();
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            // Without the process list, another copy with unsaved edits can't be ruled out.
            return true;
        }
    }

    private static bool FindAnother()
    {
        using var current = Process.GetCurrentProcess();
        var processes = Process.GetProcessesByName(current.ProcessName);

        try
        {
            return processes.Any(process => process.Id != current.Id && IsThisExecutable(process));
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    // Updating one copy leaves a portable or development copy in another folder alone.
    private static bool IsThisExecutable(Process process)
    {
        try
        {
            return string.Equals(process.MainModule?.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            return false;
        }
    }
}
