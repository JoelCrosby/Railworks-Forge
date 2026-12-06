using NSubstitute;

using RailworksForge.Core.Routes;
using RailworksForge.Reports;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class ExportAssetReportViewModelTests
{
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IStoragePickerService _picker = Substitute.For<IStoragePickerService>();
    private readonly ExportAssetReportViewModel _dialog;

    public ExportAssetReportViewModelTests()
    {
        var items = MissingAssetItem.CreateAll(
        [
            TestData.MissingAsset(@"Scenery\Canopy.xml", MissingAssetReason.ProductNotInstalled, "RSC", "ECMLNorth"),
            TestData.MissingAsset(@"Scenery\Gantry.xml", MissingAssetReason.ProductNotInstalled, "RSC", "ECMLNorth"),
            TestData.MissingAsset(@"Scenery\Oak.xml", MissingAssetReason.FileMissing, "AP", "Trees"),
        ]);

        var source = new AssetReportSource
        {
            Summary = new AssetReportSummary
            {
                RouteName = "ECML/North",
                CheckedAt = new DateTimeOffset(2026, 12, 1, 14, 32, 0, TimeSpan.Zero),
                FilesRead = 120,
                BlueprintCount = 900,
                MissingCount = 3,
            },
            All = items,
            Filtered = [items[2]],
            Selected = [items[1]],
        };

        _dialog = new ExportAssetReportViewModel(source, _clipboard, _picker);
    }

    [Fact]
    public void Preview_StartsAsCsvOfEveryRowWithoutASummary()
    {
        var lines = _dialog.Preview.Split('\n');

        Assert.True(_dialog.IsCsv);
        Assert.False(_dialog.IncludeSummary);
        Assert.Equal(4, lines.Length);
        Assert.EndsWith(@",RSC,ECMLNorth,Scenery\Canopy.xml", lines[1]);
    }

    [Fact]
    public void ByProductScope_CountsProductsSpelledInDifferentCaseOnce()
    {
        var items = MissingAssetItem.CreateAll(
        [
            TestData.MissingAsset(@"Scenery\Canopy.xml", MissingAssetReason.ProductNotInstalled, "RSC", "ECMLNorth"),
            TestData.MissingAsset(@"Scenery\Gantry.xml", MissingAssetReason.ProductNotInstalled, "rsc", "ecmlnorth"),
        ]);
        var source = new AssetReportSource
        {
            Summary = new AssetReportSummary
            {
                RouteName = "ECML",
                CheckedAt = DateTimeOffset.UnixEpoch,
                FilesRead = 1,
                BlueprintCount = 2,
                MissingCount = 2,
            },
            All = items,
            Filtered = items,
            Selected = [],
        };

        var dialog = new ExportAssetReportViewModel(source, _clipboard, _picker);

        Assert.Equal(string.Format(Strings.export_rows_by_product.CurrentValue, 1), dialog.ByProductScopeText);
    }

    [Fact]
    public void ChangingFormat_IncludesTheSummaryOutsideCsv()
    {
        _dialog.SetFormatCommand.Execute(AssetReportFormat.Markdown);

        Assert.True(_dialog.IncludeSummary);
        Assert.StartsWith($"# {Strings.report_title.CurrentValue}", _dialog.Preview);

        _dialog.SetFormatCommand.Execute(AssetReportFormat.Csv);

        Assert.False(_dialog.IncludeSummary);
    }

    [Fact]
    public void ChangingOptions_RebuildsThePreview()
    {
        _dialog.SetScopeCommand.Execute(AssetReportScope.Filtered);
        _dialog.SetFormatCommand.Execute(AssetReportFormat.Json);
        _dialog.IncludeSummary = false;

        Assert.True(_dialog.IsJson);
        Assert.DoesNotContain("checkedAt", _dialog.Preview);
        Assert.Contains("\"blueprintId\": \"Scenery\\\\Oak.xml\"", _dialog.Preview);
        Assert.DoesNotContain("Canopy", _dialog.Preview);
    }

    [Fact]
    public void ByProductScope_ListsOneRowPerProductAndLocksBlueprintColumns()
    {
        _dialog.SetScopeCommand.Execute(AssetReportScope.ByProduct);

        var lines = _dialog.Preview.Split('\n');

        Assert.False(_dialog.CanChooseBlueprintColumns);
        Assert.Equal(3, lines.Length);
        Assert.EndsWith(",RSC,ECMLNorth,2", lines[1]);
        Assert.EndsWith(",AP,Trees,1", lines[2]);
    }

    [Fact]
    public void NoColumns_DisablesCopyAndSave()
    {
        _dialog.IncludeStatus = false;
        _dialog.IncludeProvider = false;
        _dialog.IncludeProduct = false;

        Assert.True(_dialog.CopyToClipboardCommand.CanExecute(null));

        _dialog.IncludeBlueprintId = false;

        Assert.False(_dialog.HasColumns);
        Assert.False(_dialog.CopyToClipboardCommand.CanExecute(null));
        Assert.False(_dialog.SaveCommand.CanExecute(null));
    }

    [Fact]
    public void ByProductScope_WithoutProductColumns_DisablesCopy()
    {
        _dialog.IncludeStatus = false;
        _dialog.IncludeProvider = false;
        _dialog.IncludeProduct = false;

        _dialog.SetScopeCommand.Execute(AssetReportScope.ByProduct);

        Assert.False(_dialog.CopyToClipboardCommand.CanExecute(null));
    }

    [Fact]
    public async Task CopyToClipboard_CopiesTheReportAndCloses()
    {
        object? closedWith = null;
        _dialog.CloseRequested += result => closedWith = result;

        await _dialog.CopyToClipboardCommand.ExecuteAsync(null);

        await _clipboard.Received(1).SetText(Arg.Is<string>(text => text.StartsWith(_dialog.Preview)));
        Assert.Equal(Strings.asset_check_report_copied.CurrentValue, closedWith);
    }

    [Fact]
    public async Task Save_WritesTheReportToThePickedFile()
    {
        const string path = "/reports/ECML_North asset report.md";
        _dialog.SetFormatCommand.Execute(AssetReportFormat.Markdown);
        TextFileSave? saved = null;
        _picker.SaveTextFile(Arg.Do<TextFileSave>(file => saved = file)).Returns(path);
        object? closedWith = null;
        _dialog.CloseRequested += result => closedWith = result;

        await _dialog.SaveCommand.ExecuteAsync(null);

        Assert.NotNull(saved);
        Assert.Equal("ECML_North asset report.md", saved.SuggestedFileName);
        Assert.StartsWith(_dialog.Preview, saved.Contents);
        Assert.False(saved.IncludeByteOrderMark);
        Assert.Equal(string.Format(Strings.export_saved.CurrentValue, path), closedWith);
    }

    [Fact]
    public async Task Save_AsCsv_WritesAByteOrderMarkForExcel()
    {
        TextFileSave? saved = null;
        _picker.SaveTextFile(Arg.Do<TextFileSave>(file => saved = file)).Returns("/reports/report.csv");

        await _dialog.SaveCommand.ExecuteAsync(null);

        Assert.True(saved?.IncludeByteOrderMark);
    }

    [Fact]
    public async Task Save_WhenWritingFails_ShowsTheError()
    {
        _picker
            .SaveTextFile(Arg.Any<TextFileSave>())
            .Returns(Task.FromException<string?>(new UnauthorizedAccessException("Access denied")));

        await _dialog.SaveCommand.ExecuteAsync(null);

        Assert.Contains("Access denied", _dialog.ErrorMessage);
    }

    [Fact]
    public async Task Save_CancelledPicker_KeepsTheDialogOpen()
    {
        _picker.SaveTextFile(Arg.Any<TextFileSave>()).Returns((string?)null);
        var closed = false;
        _dialog.CloseRequested += _ => closed = true;

        await _dialog.SaveCommand.ExecuteAsync(null);

        Assert.False(closed);
    }
}
