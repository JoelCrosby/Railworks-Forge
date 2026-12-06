using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

using Avalonia.Collections;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Routes;
using RailworksForge.Reports;
using RailworksForge.Services;
using RailworksForge.Translations;
using RailworksForge.Util;

namespace RailworksForge.ViewModels;

public enum MissingAssetFilter
{
    All,
    ProductNotInstalled,
    FileMissing,
}

public partial class CheckAssetsViewModel : DialogViewModel
{
    private readonly IRouteAssetCheckService _assetCheck;
    private readonly IClipboardService _clipboard;
    private readonly ILauncherService _launcher;
    private readonly IDialogService _dialogs;
    private readonly ProductGroupDescription _productGrouping = new();

    public CheckAssetsViewModel(
        Route route,
        IRouteAssetCheckService assetCheck,
        IClipboardService clipboard,
        ILauncherService launcher,
        IDialogService dialogs)
    {
        Route = route;
        _assetCheck = assetCheck;
        _clipboard = clipboard;
        _launcher = launcher;
        _dialogs = dialogs;

        // Group labels show how many of each product's rows are visible, so the counts are updated before the view
        // (subscribed below) regroups on the same change.
        Assets.CollectionChanged += (_, _) => OnAssetsChanged();

        AssetsView = new DataGridCollectionView(Assets);
        AssetsView.GroupDescriptions.Add(_productGrouping);

        SelectedAssets.CollectionChanged += (_, _) => OnSelectionChanged();
    }

    public Route Route { get; }

    public SearchableCollection<MissingAssetItem> Assets { get; } = new(item => item.SearchIndex);

    public DataGridCollectionView AssetsView { get; }

    public ObservableCollection<MissingAssetItem> SelectedAssets { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    [NotifyPropertyChangedFor(nameof(HasMissing))]
    [NotifyPropertyChangedFor(nameof(IsAllFound))]
    [NotifyPropertyChangedFor(nameof(CheckedText))]
    [NotifyPropertyChangedFor(nameof(FilesRead))]
    [NotifyPropertyChangedFor(nameof(BlueprintCount))]
    [NotifyPropertyChangedFor(nameof(MissingCount))]
    [NotifyPropertyChangedFor(nameof(ProductsAffected))]
    [NotifyPropertyChangedFor(nameof(ProductsNotInstalledText))]
    [NotifyPropertyChangedFor(nameof(AllFoundText))]
    [NotifyPropertyChangedFor(nameof(ShowingText))]
    [NotifyCanExecuteChangedFor(nameof(CopyReportCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    public partial RouteAssetCheckResult? Result { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedAsset))]
    [NotifyCanExecuteChangedFor(nameof(CopyAllFieldsCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenFolderCommand))]
    [NotifyCanExecuteChangedFor(nameof(SearchWebCommand))]
    [NotifyCanExecuteChangedFor(nameof(ViewOnSteamCommand))]
    public partial MissingAssetItem? SelectedAsset { get; set; }

    [ObservableProperty]
    public partial string? SearchTerm { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShowingAll))]
    [NotifyPropertyChangedFor(nameof(IsShowingNotInstalled))]
    [NotifyPropertyChangedFor(nameof(IsShowingFileMissing))]
    public partial MissingAssetFilter StatusFilter { get; set; }

    [ObservableProperty]
    public partial bool IsGroupedByProduct { get; set; } = true;

    [ObservableProperty]
    public partial string? Notice { get; set; }

    public ProgressStepsViewModel Progress { get; } = new();

    public bool HasResult => Result is not null;

    public bool HasMissing => Result is { Missing.Count: > 0 };

    public bool IsAllFound => Result is { Missing.Count: 0 };

    public bool HasSelectedAsset => SelectedAsset is not null;

    private bool SelectedAssetHasSteamPage => SelectedAsset is { HasSteamPage: true };

    public bool HasSelection => SelectedAssets.Count > 0;

    public bool IsShowingAll => StatusFilter is MissingAssetFilter.All;

    public bool IsShowingNotInstalled => StatusFilter is MissingAssetFilter.ProductNotInstalled;

    public bool IsShowingFileMissing => StatusFilter is MissingAssetFilter.FileMissing;

    public int FilesRead => Result?.FilesRead ?? 0;

    public int BlueprintCount => Result?.BlueprintCount ?? 0;

    public int MissingCount => Result?.Missing.Count ?? 0;

    public int ProductsAffected => Assets.Source.Select(item => item.ProductGroup).Distinct().Count();

    public string ProductsNotInstalledText
    {
        get
        {
            var notInstalled = Assets.Source
                .Select(item => item.ProductGroup)
                .Distinct()
                .Count(product => product.Reason is MissingAssetReason.ProductNotInstalled);

            return string.Format(Strings.asset_check_products_not_installed.CurrentValue, notInstalled);
        }
    }

    public string CheckedText
    {
        get
        {
            if (Result is null)
            {
                return Route.Name;
            }

            var checkedAt = Result.CheckedAt.ToString("t", CultureInfo.CurrentCulture);
            var seconds = Math.Max(1, (int)Math.Round(Result.Duration.TotalSeconds));

            return string.Format(Strings.asset_check_checked.CurrentValue, Route.Name, checkedAt, seconds);
        }
    }

    public string AllFoundText => string.Format(
        Strings.asset_check_all_found_hint.CurrentValue,
        BlueprintCount,
        FilesRead);

    public string ShowingText => string.Format(Strings.asset_check_showing.CurrentValue, Assets.Count, MissingCount);

    public string SelectionText => string.Format(Strings.items_selected.CurrentValue, SelectedAssets.Count);

    protected override Task OnActivated()
    {
        return RunCheck();
    }

    partial void OnSearchTermChanged(string? value)
    {
        Assets.Filter(value);
    }

    partial void OnStatusFilterChanged(MissingAssetFilter value)
    {
        Func<MissingAssetItem, bool>? predicate = value switch
        {
            MissingAssetFilter.ProductNotInstalled => item => item.IsProductNotInstalled,
            MissingAssetFilter.FileMissing => item => item.IsFileMissing,
            _ => null,
        };

        Assets.Where(predicate);
    }

    partial void OnIsGroupedByProductChanged(bool value)
    {
        var groups = AssetsView.GroupDescriptions;

        groups.Clear();

        if (value)
        {
            groups.Add(_productGrouping);
        }
    }

    private void OnAssetsChanged()
    {
        foreach (var item in Assets.Source)
        {
            item.ProductGroup.VisibleCount = 0;
        }

        foreach (var item in Assets)
        {
            item.ProductGroup.VisibleCount++;
        }

        OnPropertyChanged(nameof(ShowingText));
    }

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionText));
        CopySelectedRowsCommand.NotifyCanExecuteChanged();
        CopyBlueprintIdsCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private Task CheckAgain()
    {
        return RunCheck();
    }

    private Task RunCheck()
    {
        var progress = new Progress<AssetCheckProgress>(ShowProgress);

        Notice = null;
        Result = null;
        SelectedAsset = null;
        SelectedAssets.Clear();
        Assets.Reset([]);
        Progress.Reset([Strings.step_route_files.CurrentValue, Strings.asset_check_step_blueprints.CurrentValue]);

        return Loading.RunAsync(
            Strings.checking_route_assets.CurrentValue,
            token => _assetCheck.CheckAssets(Route, progress, token),
            ShowResult);
    }

    private void ShowResult(RouteAssetCheckResult result)
    {
        var items = MissingAssetItem.CreateAll(result.Missing);

        Progress.Complete();
        SelectedAssets.Clear();
        Assets.Reset(items);
        Result = result;
        SelectedAsset = GetVisibleInGridOrder().FirstOrDefault();
    }

    private void ShowProgress(AssetCheckProgress progress)
    {
        if (!IsLoading)
        {
            return;
        }

        var isReadingFiles = progress.Stage is AssetCheckStage.ReadingFiles;
        var format = isReadingFiles ? Strings.step_files : Strings.step_blueprints;
        var detail = string.Format(format.CurrentValue, progress.Completed, progress.Total);

        Progress.Show(isReadingFiles ? 0 : 1, progress.Completed, progress.Total, detail);
    }

    // Results are cleared when a check starts, so a cancelled check leaves nothing to show.
    [RelayCommand]
    private void CancelCheck()
    {
        Loading.Cancel();
        RequestClose(null);
    }

    [RelayCommand]
    private void ShowStatus(MissingAssetFilter filter)
    {
        StatusFilter = filter;
    }

    [RelayCommand(CanExecute = nameof(HasResult))]
    private async Task CopyReport()
    {
        var options = new AssetReportOptions { Format = AssetReportFormat.PlainText };
        var report = AssetReportWriter.Write(CreateSummary(), Assets.Source, options);

        await _clipboard.SetText(report);

        Notice = Strings.asset_check_report_copied.CurrentValue;
    }

    [RelayCommand(CanExecute = nameof(HasResult))]
    private async Task Export()
    {
        var source = new AssetReportSource
        {
            Summary = CreateSummary(),
            All = Assets.Source.ToList(),
            Filtered = GetVisibleInGridOrder(),
            Selected = GetSelectedInGridOrder(),
        };

        var dialog = _dialogs.Create<ExportAssetReportViewModel>(source);
        var message = await _dialogs.Show(dialog);

        if (message is not null)
        {
            Notice = message;
        }
    }

    [RelayCommand]
    private async Task FullReport()
    {
        var target = new ContentReportTarget(Route, null);
        var dialog = _dialogs.Create<ExportContentReportViewModel>(target);
        var message = await _dialogs.Show(dialog);

        if (message is not null)
        {
            Notice = message;
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task CopySelectedRows()
    {
        var selected = GetSelectedInGridOrder();
        var options = new AssetReportOptions
        {
            Format = AssetReportFormat.TabSeparated,
            IncludeSummary = false,
            IncludeColumnHeaders = false,
        };

        var rows = AssetReportWriter.Write(CreateSummary(), selected, options);

        await _clipboard.SetText(rows);

        Notice = string.Format(Strings.asset_check_rows_copied.CurrentValue, selected.Count);
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task CopyBlueprintIds()
    {
        var selected = GetSelectedInGridOrder();
        var blueprintIds = string.Join('\n', selected.Select(item => item.BlueprintId));

        await _clipboard.SetText(blueprintIds);

        Notice = string.Format(Strings.asset_check_rows_copied.CurrentValue, selected.Count);
    }

    [RelayCommand]
    private async Task CopyField(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        await _clipboard.SetText(value);

        Notice = string.Format(Strings.asset_check_field_copied.CurrentValue, value);
    }

    [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
    private async Task CopyAllFields()
    {
        var asset = SelectedAsset!;
        string[] lines =
        [
            $"{Strings.provider.CurrentValue}: {asset.Provider}",
            $"{Strings.product.CurrentValue}: {asset.Product}",
            $"{Strings.blueprint_id.CurrentValue}: {asset.BlueprintId}",
            $"{Strings.report_expected_path.CurrentValue}: {asset.ExpectedPath}",
            $"{Strings.report_status.CurrentValue}: {asset.StatusText}",
        ];

        await _clipboard.SetText(string.Join('\n', lines));

        Notice = Strings.asset_check_fields_copied.CurrentValue;
    }

    [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
    private void OpenFolder()
    {
        var nearestDirectory = SelectedAsset!.Asset.Blueprint.GetNearestExistingDirectory();

        _launcher.OpenDirectory(nearestDirectory);
    }

    [RelayCommand(CanExecute = nameof(HasSelectedAsset))]
    private void SearchWeb()
    {
        var asset = SelectedAsset!;
        var query = Uri.EscapeDataString($"Train Simulator {asset.Provider} {asset.Product}");

        _launcher.OpenUri($"https://duckduckgo.com/?q={query}");
    }

    [RelayCommand(CanExecute = nameof(SelectedAssetHasSteamPage))]
    private void ViewOnSteam()
    {
        _launcher.OpenUri(SelectedAsset!.SteamUrl!);
    }

    private List<MissingAssetItem> GetVisibleInGridOrder()
    {
        return AssetsView.OfType<MissingAssetItem>().ToList();
    }

    private List<MissingAssetItem> GetSelectedInGridOrder()
    {
        var selected = SelectedAssets.ToHashSet();

        return GetVisibleInGridOrder().Where(selected.Contains).ToList();
    }

    private AssetReportSummary CreateSummary()
    {
        return new AssetReportSummary
        {
            RouteName = Route.Name,
            CheckedAt = Result?.CheckedAt ?? DateTimeOffset.Now,
            FilesRead = FilesRead,
            BlueprintCount = BlueprintCount,
            MissingCount = MissingCount,
        };
    }
}
