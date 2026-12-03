using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

using Avalonia;

using Echoes;

using RailworksForge.Core.Config;
using RailworksForge.Core.Diagnostics;
using RailworksForge.Services;
using RailworksForge.Translations;

using Serilog;

namespace RailworksForge;

// The report is shown by a second process, because the one that failed can no longer be trusted to open a window.
// When that process can't open one either, such as when native libraries are missing, Windows shows a message box.
internal static class CrashHandler
{
    private const string CrashReportArgument = "--crash-report";

    private static int _hasReported;

    public static void Report(Exception exception)
    {
        var isFirstReport = Interlocked.Exchange(ref _hasReported, 1) == 0;

        if (!isFirstReport)
        {
            return;
        }

        var report = TryCreateReport(exception);
        var isShown = report.FilePath is not null && TryStartReporter(report.FilePath);

        if (!isShown)
        {
            ShowMessageBox(exception, report);
        }
    }

    public static string? GetReportPath(string[] args)
    {
        return args is [CrashReportArgument, var path] ? path : null;
    }

    public static void ShowReport(string path, AppBuilder builder)
    {
        if (CrashReports.Load(path) is not {} report)
        {
            return;
        }

        CrashReportApp.Report = report;

        try
        {
            ApplyLanguage();
            builder.StartWithClassicDesktopLifetime([]);
        }
        catch (Exception exception)
        {
            ShowMessageBox(exception, report);
        }
    }

    public static CultureInfo GetCulture(string? language)
    {
        try
        {
            return CultureInfo.GetCultureInfo(language ?? string.Empty);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.GetCultureInfo("en-GB");
        }
    }

    private static CrashReport TryCreateReport(Exception exception)
    {
        try
        {
            var report = CrashReports.Create(exception, AppInfo.Version);

            return CrashReports.Save(report);
        }
        catch (Exception reportFailure)
        {
            Log.Error(reportFailure, "Could not create a crash report");

            return new CrashReport { Summary = exception.Message, Text = exception.ToString() };
        }
    }

    private static void ApplyLanguage()
    {
        var language = new SettingsService().Current.Language;

        TranslationProvider.SetCulture(GetCulture(language));
    }

    private static bool TryStartReporter(string reportPath)
    {
        try
        {
            if (Environment.ProcessPath is not {} processPath)
            {
                return false;
            }

            var startInfo = new ProcessStartInfo(processPath) { UseShellExecute = false };
            var isDotnetHost = Path.GetFileNameWithoutExtension(processPath) == "dotnet";

            if (isDotnetHost)
            {
                startInfo.ArgumentList.Add(Environment.GetCommandLineArgs()[0]);
            }

            startInfo.ArgumentList.Add(CrashReportArgument);
            startInfo.ArgumentList.Add(reportPath);

            using var reporter = Process.Start(startInfo);

            return reporter is not null;
        }
        catch (Exception exception)
        {
            Log.Error(exception, "Could not start the crash reporter");

            return false;
        }
    }

    private static void ShowMessageBox(Exception exception, CrashReport report)
    {
        var description = ErrorMessages.Describe(exception);
        var location = report.FilePath is null ? string.Empty : string.Format(Strings.crash_report_saved.CurrentValue, report.FilePath);
        var message = $"{description}\n\n{report.Summary}\n\n{location}".Trim();

        if (OperatingSystem.IsWindows())
        {
            const uint errorIcon = 0x10;

            _ = MessageBox(IntPtr.Zero, message, Strings.crash_title.CurrentValue, errorIcon);

            return;
        }

        Console.Error.WriteLine(message);
    }

    [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(IntPtr owner, string text, string caption, uint type);
}
