using System;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Config;
using RailworksForge.Core.Diagnostics;
using RailworksForge.Services;
using RailworksForge.Translations;

using Serilog;

namespace RailworksForge.ViewModels;

public partial class ErrorReportViewModel(
    IClipboardService clipboard,
    ILauncherService launcher,
    IAppLifetimeService lifetime,
    AppDirectories directories,
    CrashReport report) : DialogViewModel
{
    private const int MaxIssueTitleLength = 120;

    public bool IsCrash { get; init; }

    public string ReportText => report.Text;

    public string Title => IsCrash ? Strings.crash_title.CurrentValue : Strings.error_details.CurrentValue;

    public string Description => IsCrash ? Strings.crash_description.CurrentValue : Strings.error_details_description.CurrentValue;

    [ObservableProperty]
    public partial bool IsCopied { get; set; }

    [RelayCommand]
    private async Task CopyReport()
    {
        // Windows refuses the clipboard while another program holds it.
        try
        {
            await clipboard.SetText(report.Text);

            IsCopied = true;
        }
        catch (Exception exception)
        {
            Log.Warning(exception, "Could not copy the report");

            IsCopied = false;
        }
    }

    // Windows can't open very long links, so the report itself travels on the clipboard.
    [RelayCommand]
    private async Task ReportProblem()
    {
        await CopyReport();

        var isLong = report.Summary.Length > MaxIssueTitleLength;
        var title = isLong ? report.Summary[..MaxIssueTitleLength] : report.Summary;
        var body = IsCopied ? Strings.issue_body.CurrentValue : string.Empty;
        var query = $"title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}";

        launcher.OpenUri($"{AppInfo.SourceCodeUri}/issues/new?{query}");
    }

    [RelayCommand]
    private void OpenLogsFolder()
    {
        launcher.OpenOrCreateDirectory(directories.Logs);
    }

    [RelayCommand]
    private void Restart()
    {
        lifetime.Restart();
    }
}
