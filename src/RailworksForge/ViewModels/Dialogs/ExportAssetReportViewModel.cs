using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Reports;
using RailworksForge.Services;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public enum AssetReportScope
{
    All,
    Filtered,
    Selected,
    ByProduct,
}

public partial class ExportAssetReportViewModel : DialogViewModel<string>
{
    private const int PreviewLineCount = 14;

    private static readonly HashSet<string> OptionProperties =
    [
        nameof(Format),
        nameof(Scope),
        nameof(IncludeStatus),
        nameof(IncludeProvider),
        nameof(IncludeProduct),
        nameof(IncludeBlueprintId),
        nameof(IncludeExpectedPath),
        nameof(IncludeRouteFileCount),
        nameof(IncludeSteamPage),
        nameof(IncludeSummary),
    ];

    private readonly AssetReportSource _source;
    private readonly IClipboardService _clipboard;
    private readonly IStoragePickerService _picker;

    public ExportAssetReportViewModel(
        AssetReportSource source,
        IClipboardService clipboard,
        IStoragePickerService picker)
    {
        _source = source;
        _clipboard = clipboard;
        _picker = picker;

        UpdatePreview();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCsv))]
    [NotifyPropertyChangedFor(nameof(IsJson))]
    [NotifyPropertyChangedFor(nameof(IsMarkdown))]
    [NotifyPropertyChangedFor(nameof(IsPlainText))]
    public partial AssetReportFormat Format { get; set; } = AssetReportFormat.Csv;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAllScope))]
    [NotifyPropertyChangedFor(nameof(IsFilteredScope))]
    [NotifyPropertyChangedFor(nameof(IsSelectedScope))]
    [NotifyPropertyChangedFor(nameof(IsByProductScope))]
    [NotifyPropertyChangedFor(nameof(CanChooseBlueprintColumns))]
    public partial AssetReportScope Scope { get; set; }

    [ObservableProperty]
    public partial bool IncludeStatus { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeProvider { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeProduct { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeBlueprintId { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeExpectedPath { get; set; }

    [ObservableProperty]
    public partial bool IncludeRouteFileCount { get; set; }

    [ObservableProperty]
    public partial bool IncludeSteamPage { get; set; }

    // Off for CSV, where the summary lines would land in the spreadsheet as data rows.
    [ObservableProperty]
    public partial bool IncludeSummary { get; set; }

    [ObservableProperty]
    public partial string Preview { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PreviewInfo { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyToClipboardCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool HasColumns { get; set; } = true;

    public string Subtitle => string.Format(
        Strings.export_subtitle.CurrentValue,
        _source.Summary.RouteName,
        _source.All.Count,
        ProductCount);

    public bool IsCsv => Format is AssetReportFormat.Csv;

    public bool IsJson => Format is AssetReportFormat.Json;

    public bool IsMarkdown => Format is AssetReportFormat.Markdown;

    public bool IsPlainText => Format is AssetReportFormat.PlainText;

    public bool IsAllScope => Scope is AssetReportScope.All;

    public bool IsFilteredScope => Scope is AssetReportScope.Filtered;

    public bool IsSelectedScope => Scope is AssetReportScope.Selected;

    public bool IsByProductScope => Scope is AssetReportScope.ByProduct;

    public bool CanChooseBlueprintColumns => !IsByProductScope;

    public bool HasSelection => _source.Selected.Count > 0;

    public string AllScopeText => string.Format(Strings.export_rows_all.CurrentValue, _source.All.Count);

    public string FilteredScopeText => string.Format(Strings.export_rows_filtered.CurrentValue, _source.Filtered.Count);

    public string SelectedScopeText => string.Format(Strings.export_rows_selected.CurrentValue, _source.Selected.Count);

    public string ByProductScopeText => string.Format(Strings.export_rows_by_product.CurrentValue, ProductCount);

    private int ProductCount => _source.All.Select(item => item.ProductName).Distinct().Count();

    partial void OnFormatChanged(AssetReportFormat value)
    {
        IncludeSummary = value is not AssetReportFormat.Csv;
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        var isOption = e.PropertyName is not null && OptionProperties.Contains(e.PropertyName);

        if (isOption)
        {
            UpdatePreview();
        }
    }

    [RelayCommand]
    private void SetFormat(AssetReportFormat format)
    {
        Format = format;
    }

    [RelayCommand]
    private void SetScope(AssetReportScope scope)
    {
        Scope = scope;
    }

    [RelayCommand(CanExecute = nameof(HasColumns))]
    private async Task CopyToClipboard()
    {
        var report = BuildReport();

        await _clipboard.SetText(report);

        Close(Strings.asset_check_report_copied.CurrentValue);
    }

    [RelayCommand(CanExecute = nameof(HasColumns))]
    private async Task Save()
    {
        var extension = AssetReportWriter.GetFileExtension(Format);
        var fileType = new FileTypeFilter(extension.ToUpperInvariant(), [$"*.{extension}"]);
        var file = new TextFileSave
        {
            Title = Strings.export_save_title.CurrentValue,
            SuggestedFileName = GetSuggestedFileName(extension),
            FileType = fileType,
            Contents = BuildReport(),
            IncludeByteOrderMark = Format is AssetReportFormat.Csv,
        };

        try
        {
            var path = await _picker.SaveTextFile(file);

            if (path is not null)
            {
                Close(string.Format(Strings.export_saved.CurrentValue, path));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            ErrorMessage = ErrorMessages.Describe(exception);
        }
    }

    private string BuildReport()
    {
        var items = Scope switch
        {
            AssetReportScope.Filtered => _source.Filtered,
            AssetReportScope.Selected => _source.Selected,
            _ => _source.All,
        };

        return AssetReportWriter.Write(_source.Summary, items, CreateOptions());
    }

    private AssetReportOptions CreateOptions()
    {
        return new AssetReportOptions
        {
            Format = Format,
            Columns = GetColumns(),
            IsByProduct = IsByProductScope,
            IncludeSummary = IncludeSummary,
        };
    }

    private AssetReportColumns GetColumns()
    {
        var columns = AssetReportColumns.None;

        columns |= IncludeStatus ? AssetReportColumns.Status : AssetReportColumns.None;
        columns |= IncludeProvider ? AssetReportColumns.Provider : AssetReportColumns.None;
        columns |= IncludeProduct ? AssetReportColumns.Product : AssetReportColumns.None;
        columns |= IncludeBlueprintId ? AssetReportColumns.BlueprintId : AssetReportColumns.None;
        columns |= IncludeExpectedPath ? AssetReportColumns.ExpectedPath : AssetReportColumns.None;
        columns |= IncludeRouteFileCount ? AssetReportColumns.RouteFileCount : AssetReportColumns.None;
        columns |= IncludeSteamPage ? AssetReportColumns.SteamPage : AssetReportColumns.None;

        return columns;
    }

    private void UpdatePreview()
    {
        var writtenColumns = AssetReportWriter.GetWrittenColumns(CreateOptions());
        var report = BuildReport();
        var lines = report.TrimEnd('\n').Split('\n');
        var previewLines = lines.Take(PreviewLineCount).ToList();
        var size = FormatSize(Encoding.UTF8.GetByteCount(report));

        HasColumns = writtenColumns is not AssetReportColumns.None;
        ErrorMessage = null;
        Preview = string.Join('\n', previewLines);
        PreviewInfo = string.Format(Strings.export_preview_info.CurrentValue, previewLines.Count, lines.Length, size);
    }

    private static string FormatSize(int bytes)
    {
        if (bytes < 1024)
        {
            return string.Format(Strings.export_size_bytes.CurrentValue, bytes);
        }

        var kilobytes = bytes / 1024.0;

        return string.Format(Strings.export_size_kb.CurrentValue, kilobytes);
    }

    private string GetSuggestedFileName(string extension)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var safeCharacters = _source.Summary.RouteName.Select(c => invalidCharacters.Contains(c) ? '_' : c).ToArray();
        var safeRouteName = new string(safeCharacters);

        return string.Format(Strings.export_file_name.CurrentValue, safeRouteName, extension);
    }
}
