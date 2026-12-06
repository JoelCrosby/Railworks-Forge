using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.ContentReports;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Reports;
using RailworksForge.Services;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

// Scenario is null for a report on the whole route.
public sealed record ContentReportTarget(Route Route, Scenario? Scenario);

public partial class ExportContentReportViewModel : DialogViewModel<string>
{
    private const int PreviewLineLimit = 400;

    private static readonly HashSet<string> OptionProperties =
    [
        nameof(Report),
        nameof(Format),
        nameof(ProductFilter),
        nameof(LeaveOutBaseGame),
        nameof(Detail),
        nameof(IncludeStatusColumn),
        nameof(IncludeProductColumn),
        nameof(IncludeSourceColumn),
        nameof(IncludeStorePageColumn),
        nameof(IncludeBlueprintsUsedColumn),
        nameof(IncludeMissingColumn),
        nameof(IncludeUsedByColumn),
        nameof(IncludeProductFolderColumn),
        nameof(IncludeSummary),
        nameof(IncludeRouteScenery),
        nameof(IncludeScenarios),
    ];

    private readonly ContentReportTarget _target;
    private readonly IContentReportService _reports;
    private readonly IClipboardService _clipboard;
    private readonly IStoragePickerService _picker;

    // A scenario report reads the route's scenery only once it is first asked for; until then the toggle can't filter.
    private bool _hasReadRouteScenery;
    private ContentReportProgress? _lastProgress;

    public ExportContentReportViewModel(
        ContentReportTarget target,
        IContentReportService reports,
        IClipboardService clipboard,
        IStoragePickerService picker)
    {
        _target = target;
        _reports = reports;
        _clipboard = clipboard;
        _picker = picker;

        IncludeRouteScenery = !IsScenarioReport;

        Loading.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(LoadingOperation.HasError))
            {
                OnPropertyChanged(nameof(ShowsOptions));
            }
        };
    }

    public ObservableCollection<ContentReportStepViewModel> Steps { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReport))]
    [NotifyPropertyChangedFor(nameof(ShowsOptions))]
    [NotifyPropertyChangedFor(nameof(RouteSceneryText))]
    [NotifyPropertyChangedFor(nameof(ScenariosText))]
    public partial ContentReport? Report { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMarkdown))]
    [NotifyPropertyChangedFor(nameof(IsCsv))]
    [NotifyPropertyChangedFor(nameof(IsJson))]
    [NotifyPropertyChangedFor(nameof(IsPlainText))]
    [NotifyPropertyChangedFor(nameof(CanChooseColumns))]
    public partial ContentReportFormat Format { get; set; } = ContentReportFormat.Markdown;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAllProducts))]
    [NotifyPropertyChangedFor(nameof(IsOnlyMissingProducts))]
    public partial ContentProductFilter ProductFilter { get; set; } = ContentProductFilter.All;

    [ObservableProperty]
    public partial bool LeaveOutBaseGame { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsProductsOnlyDetail))]
    [NotifyPropertyChangedFor(nameof(IsMissingBlueprintsDetail))]
    [NotifyPropertyChangedFor(nameof(IsUsersDetail))]
    public partial ContentReportDetail Detail { get; set; } = ContentReportDetail.ProductsOnly;

    [ObservableProperty]
    public partial bool IncludeStatusColumn { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeProductColumn { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeSourceColumn { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeStorePageColumn { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeBlueprintsUsedColumn { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeMissingColumn { get; set; } = true;

    [ObservableProperty]
    public partial bool IncludeUsedByColumn { get; set; }

    [ObservableProperty]
    public partial bool IncludeProductFolderColumn { get; set; }

    [ObservableProperty]
    public partial bool IncludeSummary { get; set; } = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUsers))]
    public partial bool IncludeRouteScenery { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUsers))]
    public partial bool IncludeScenarios { get; set; } = true;

    [ObservableProperty]
    public partial int ProductCount { get; private set; }

    [ObservableProperty]
    public partial int InstalledCount { get; private set; }

    [ObservableProperty]
    public partial int PartlyInstalledCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotInstalled))]
    public partial int NotInstalledCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AllProductsText))]
    public partial int AllProductsCount { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OnlyMissingProductsText))]
    public partial int MissingContentCount { get; private set; }

    [ObservableProperty]
    public partial int ReadingProgress { get; private set; }

    [ObservableProperty]
    public partial string Preview { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string PreviewInfo { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string? ErrorMessage { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyToClipboardCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool CanExport { get; private set; }

    public bool IsScenarioReport => _target.Scenario is not null;

    public bool IsRouteReport => !IsScenarioReport;

    public string Subtitle => _target.Scenario is {} scenario
        ? string.Format(Strings.content_report_subject_scenario.CurrentValue, scenario.Name, _target.Route.Name)
        : _target.Route.Name;

    public bool HasReport => Report is not null;

    // The error card takes the same space as the options, so a failed route-scenery read of a scenario report hides
    // them until the error is retried or dismissed.
    public bool ShowsOptions => HasReport && !IsLoading && !Loading.HasError;

    public bool HasNotInstalled => NotInstalledCount > 0;

    public bool IsMarkdown => Format is ContentReportFormat.Markdown;

    public bool IsCsv => Format is ContentReportFormat.Csv;

    public bool IsJson => Format is ContentReportFormat.Json;

    public bool IsPlainText => Format is ContentReportFormat.PlainText;

    public bool CanChooseColumns => !IsJson;

    public bool IsAllProducts => ProductFilter is ContentProductFilter.All;

    public bool IsOnlyMissingProducts => ProductFilter is ContentProductFilter.OnlyMissing;

    public bool IsProductsOnlyDetail => Detail is ContentReportDetail.ProductsOnly;

    public bool IsMissingBlueprintsDetail => Detail is ContentReportDetail.WithMissingBlueprints;

    public bool IsUsersDetail => Detail is ContentReportDetail.WithUsers;

    // A scenario report always includes its scenario, so only a route report can leave everything out.
    public bool HasUsers => IsScenarioReport || IncludeRouteScenery || IncludeScenarios;

    public string RouteSceneryText
    {
        get
        {
            var filesRead = Report?.RouteFilesRead ?? 0;

            if (IsRouteReport)
            {
                return string.Format(Strings.content_report_include_route_scenery.CurrentValue, filesRead);
            }

            return _hasReadRouteScenery
                ? string.Format(Strings.content_report_include_own_route_scenery_read.CurrentValue, filesRead)
                : Strings.content_report_include_own_route_scenery.CurrentValue;
        }
    }

    public string ScenariosText
    {
        get
        {
            var scenariosRead = Report?.ScenariosRead ?? 0;
            var unreadableCount = Report?.Errors.Count ?? 0;

            if (unreadableCount is 0)
            {
                return string.Format(Strings.content_report_include_scenarios.CurrentValue, scenariosRead);
            }

            var unreadableText = Strings.content_report_include_scenarios_unreadable.CurrentValue;

            return string.Format(unreadableText, scenariosRead, unreadableCount);
        }
    }

    public string AllProductsText => string.Format(Strings.content_report_products_all.CurrentValue, AllProductsCount);

    public string OnlyMissingProductsText => string.Format(
        Strings.content_report_products_only_missing.CurrentValue,
        MissingContentCount);

    protected override Task OnActivated()
    {
        return ReadContent(includeRouteScenery: IsRouteReport);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.PropertyName is nameof(IsLoading))
        {
            OnPropertyChanged(nameof(ShowsOptions));
            UpdateCanExport();

            return;
        }

        var isOption = e.PropertyName is not null && OptionProperties.Contains(e.PropertyName);

        if (isOption)
        {
            UpdatePreview();
        }
    }

    // Spreadsheets read the first row as the column headers, so CSV starts without the summary lines.
    partial void OnFormatChanged(ContentReportFormat value)
    {
        IncludeSummary = value is not ContentReportFormat.Csv;
    }

    partial void OnIncludeRouteSceneryChanged(bool value)
    {
        var needsRouteScenery = value && IsScenarioReport && Report is not null && !_hasReadRouteScenery;

        if (needsRouteScenery)
        {
            _ = ReadScenarioRouteScenery();
        }
    }

    internal void ShowReport(ContentReport report, bool includesRouteScenery)
    {
        foreach (var step in Steps)
        {
            step.State = ContentReportStepState.Done;
        }

        _hasReadRouteScenery = includesRouteScenery;
        ReadingProgress = 100;
        Report = report;

        if (includesRouteScenery)
        {
            IncludeRouteScenery = true;
        }
    }

    private async Task ReadScenarioRouteScenery()
    {
        await ReadContent(includeRouteScenery: true);

        if (!_hasReadRouteScenery)
        {
            IncludeRouteScenery = false;
        }
    }

    private Task ReadContent(bool includeRouteScenery)
    {
        var progress = new Progress<ContentReportProgress>(ShowProgress);

        ResetSteps(includeRouteScenery);

        return Loading.RunAsync(
            Strings.content_report_reading.CurrentValue,
            token => BuildReport(includeRouteScenery, progress, token),
            report => ShowReport(report, includeRouteScenery));
    }

    private Task<ContentReport> BuildReport(
        bool includeRouteScenery,
        IProgress<ContentReportProgress> progress,
        CancellationToken cancellationToken)
    {
        if (_target.Scenario is {} scenario)
        {
            return _reports.BuildForScenario(scenario, includeRouteScenery, progress, cancellationToken);
        }

        return _reports.BuildForRoute(_target.Route, includeRouteScenery, true, progress, cancellationToken);
    }

    private void ResetSteps(bool includeRouteScenery)
    {
        var scenariosTitle = IsScenarioReport
            ? Strings.content_report_step_scenario.CurrentValue
            : Strings.content_report_step_scenarios.CurrentValue;

        Steps.Clear();
        ReadingProgress = 0;
        _lastProgress = null;

        if (includeRouteScenery)
        {
            var routeFilesTitle = Strings.content_report_step_route_files.CurrentValue;

            Steps.Add(new ContentReportStepViewModel(ContentReportStage.ReadingRouteFiles, routeFilesTitle));
        }

        var matchingTitle = Strings.content_report_step_matching.CurrentValue;

        Steps.Add(new ContentReportStepViewModel(ContentReportStage.ReadingScenarios, scenariosTitle));
        Steps.Add(new ContentReportStepViewModel(ContentReportStage.MatchingSources, matchingTitle));
    }

    private void ShowProgress(ContentReportProgress progress)
    {
        if (!IsLoading)
        {
            return;
        }

        // Parallel reads can deliver their updates out of order; an older one would move the bar backwards. Each stage
        // opens with a count of 0, which always starts it again, so a retried read isn't held back by the failed one.
        var isSameStage = _lastProgress?.Stage == progress.Stage;
        var isStageStart = progress.Completed is 0;
        var isOlderUpdate = isSameStage && !isStageStart && progress.Completed < _lastProgress!.Completed;

        if (isOlderUpdate)
        {
            return;
        }

        _lastProgress = progress;

        var hasTotal = progress.Total > 0;
        var isPastStage = true;

        ReadingProgress = hasTotal ? (int)(100L * progress.Completed / progress.Total) : 0;

        foreach (var step in Steps)
        {
            if (step.Stage == progress.Stage)
            {
                step.State = ContentReportStepState.Active;
                step.Detail = DescribeProgress(progress);
                isPastStage = false;

                continue;
            }

            step.State = isPastStage ? ContentReportStepState.Done : ContentReportStepState.Pending;
        }
    }

    private static string DescribeProgress(ContentReportProgress progress)
    {
        var (completed, total) = (progress.Completed, progress.Total);

        if (progress.Stage is ContentReportStage.ReadingRouteFiles)
        {
            return string.Format(Strings.content_report_step_files.CurrentValue, completed, total);
        }

        if (progress.Stage is ContentReportStage.MatchingSources)
        {
            return string.Format(Strings.content_report_step_blueprints.CurrentValue, completed, total);
        }

        if (progress.CurrentName is {} name)
        {
            return string.Format(Strings.content_report_step_count_current.CurrentValue, completed, total, name);
        }

        return string.Format(Strings.content_report_step_count.CurrentValue, completed, total);
    }

    [RelayCommand]
    private void CancelReading()
    {
        var hasEarlierReport = Report is not null;

        Loading.Cancel();

        if (!hasEarlierReport)
        {
            RequestClose(null);
        }
    }

    [RelayCommand]
    private void SetFormat(ContentReportFormat format)
    {
        Format = format;
    }

    [RelayCommand]
    private void SetProductFilter(ContentProductFilter filter)
    {
        ProductFilter = filter;
    }

    [RelayCommand]
    private void SetDetail(ContentReportDetail detail)
    {
        Detail = detail;
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task CopyToClipboard()
    {
        var report = WriteReport();

        await _clipboard.SetText(report);

        Close(Strings.asset_check_report_copied.CurrentValue);
    }

    [RelayCommand(CanExecute = nameof(CanExport))]
    private async Task Save()
    {
        var extension = ContentReportWriter.GetFileExtension(Format);
        var fileType = new FileTypeFilter(extension.ToUpperInvariant(), [$"*.{extension}"]);
        var file = new TextFileSave
        {
            Title = Strings.content_report_save_title.CurrentValue,
            SuggestedFileName = GetSuggestedFileName(extension),
            FileType = fileType,
            Contents = WriteReport(),
            IncludeByteOrderMark = Format is ContentReportFormat.Csv,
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

    private string WriteReport()
    {
        return ContentReportWriter.Write(Report!, CreateOptions());
    }

    private ContentReportOptions CreateOptions()
    {
        var includesRouteScenery = IncludeRouteScenery && _hasReadRouteScenery;
        var isUsersDetailForScenario = IsScenarioReport && Detail is ContentReportDetail.WithUsers;
        var detail = isUsersDetailForScenario ? ContentReportDetail.WithMissingBlueprints : Detail;

        return new ContentReportOptions
        {
            Format = Format,
            ProductFilter = ProductFilter,
            LeaveOutBaseGame = LeaveOutBaseGame,
            Detail = detail,
            Columns = GetColumns(),
            IncludeSummary = IncludeSummary,
            IncludeRouteScenery = includesRouteScenery,
            IncludeScenarios = IncludeScenarios,
            AppVersion = AppInfo.Version,
        };
    }

    private ContentReportColumns GetColumns()
    {
        var columns = ContentReportColumns.None;

        columns |= IncludeStatusColumn ? ContentReportColumns.Status : ContentReportColumns.None;
        columns |= IncludeProductColumn ? ContentReportColumns.Product : ContentReportColumns.None;
        columns |= IncludeSourceColumn ? ContentReportColumns.Source : ContentReportColumns.None;
        columns |= IncludeStorePageColumn ? ContentReportColumns.StorePage : ContentReportColumns.None;
        columns |= IncludeBlueprintsUsedColumn ? ContentReportColumns.BlueprintsUsed : ContentReportColumns.None;
        columns |= IncludeMissingColumn ? ContentReportColumns.Missing : ContentReportColumns.None;
        columns |= IncludeUsedByColumn ? ContentReportColumns.UsedBy : ContentReportColumns.None;
        columns |= IncludeProductFolderColumn ? ContentReportColumns.ProductFolder : ContentReportColumns.None;

        return columns;
    }

    private void UpdatePreview()
    {
        ErrorMessage = null;

        if (Report is null)
        {
            Preview = string.Empty;
            PreviewInfo = string.Empty;
            UpdateCanExport();

            return;
        }

        var options = CreateOptions();
        var counts = ContentReportWriter.GetCounts(Report, options);
        var text = ContentReportWriter.Write(Report, options);
        var lines = text.TrimEnd('\n').Split('\n');
        var isTruncated = lines.Length > PreviewLineLimit;
        var previewText = isTruncated ? string.Join('\n', lines, 0, PreviewLineLimit) : text.TrimEnd('\n');
        var size = FormatSize(Encoding.UTF8.GetByteCount(text));
        var formatName = GetFormatName();

        ProductCount = counts.Products;
        InstalledCount = counts.Installed;
        PartlyInstalledCount = counts.PartlyInstalled;
        NotInstalledCount = counts.NotInstalled;
        AllProductsCount = counts.Products;
        MissingContentCount = counts.NotInstalled + counts.PartlyInstalled;
        Preview = previewText;
        PreviewInfo = string.Format(Strings.content_report_preview_info.CurrentValue, formatName, lines.Length, size);

        UpdateCanExport();
    }

    private void UpdateCanExport()
    {
        var hasColumns = IsJson || GetColumns() is not ContentReportColumns.None;

        CanExport = HasReport && !IsLoading && HasUsers && hasColumns;
    }

    private string GetFormatName()
    {
        var name = Format switch
        {
            ContentReportFormat.Csv => Strings.export_format_csv,
            ContentReportFormat.Json => Strings.export_format_json,
            ContentReportFormat.PlainText => Strings.export_format_text,
            _ => Strings.export_format_markdown,
        };

        return name.CurrentValue;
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
        var subjectName = _target.Scenario?.Name ?? _target.Route.Name;
        var invalidCharacters = Path.GetInvalidFileNameChars();
        var safeName = new StringBuilder(subjectName.Length);

        foreach (var character in subjectName)
        {
            var isInvalid = Array.IndexOf(invalidCharacters, character) >= 0;

            safeName.Append(isInvalid ? '_' : character);
        }

        return string.Format(Strings.content_report_file_name.CurrentValue, safeName, extension);
    }
}
