using System;
using System.Linq;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace RailworksForge.Util;

public static class Utils
{
    public static Window GetApplicationWindow()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { } window })
        {
            return window;
        }

        throw new Exception("could not get application window");
    }

    // Dialogs open from other dialogs, so new windows and pickers belong to the newest visible window, not always to
    // the main window, or the dialog underneath stays usable.
    public static Window GetTopWindow()
    {
        var mainWindow = GetApplicationWindow();

        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime lifetime)
        {
            return mainWindow;
        }

        return lifetime.Windows.LastOrDefault(window => window.IsVisible) ?? mainWindow;
    }
}
