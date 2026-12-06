using System.ComponentModel;

using Avalonia.Collections;

using NSubstitute;

using RailworksForge.Core.Content;
using RailworksForge.Core.ContentReports;
using RailworksForge.Core.Routes;
using RailworksForge.Reports;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class CheckAssetsViewModelTests
{
    private readonly Route _route = TestData.Route();
    private readonly IRouteAssetCheckService _assetCheck = Substitute.For<IRouteAssetCheckService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly ILauncherService _launcher = Substitute.For<ILauncherService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();

    private readonly MissingAsset _canopy = NotInstalled(@"Scenery\Canopy.xml");
    private readonly MissingAsset _gantry = NotInstalled(@"Scenery\Gantry.xml");
    private readonly MissingAsset _oak = TestData.MissingAsset(
        @"Scenery\Oak.xml",
        MissingAssetReason.FileMissing,
        "AP",
        "Trees");

    private static MissingAsset NotInstalled(string blueprintId, string provider = "RSC", string product = "ECMLNorth")
    {
        return TestData.MissingAsset(blueprintId, MissingAssetReason.ProductNotInstalled, provider, product);
    }

    private CheckAssetsViewModel CreateDialog(RouteAssetCheckResult result)
    {
        _assetCheck
            .CheckAssets(_route, Arg.Any<IProgress<AssetCheckProgress>>(), Arg.Any<CancellationToken>())
            .Returns(result);

        return new CheckAssetsViewModel(_route, _assetCheck, _clipboard, _launcher, _dialogs);
    }

    [Fact]
    public async Task Activate_ShowsTheMissingAssetsAndSummary()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy, _gantry, _oak));

        await dialog.Activate();

        Assert.Equal([_canopy, _gantry, _oak], dialog.Assets.Select(item => item.Asset));
        Assert.True(dialog.HasMissing);
        Assert.False(dialog.IsAllFound);
        Assert.Equal(120, dialog.FilesRead);
        Assert.Equal(900, dialog.BlueprintCount);
        Assert.Equal(3, dialog.MissingCount);
        Assert.Equal(2, dialog.ProductsAffected);
        Assert.Same(_canopy, dialog.SelectedAsset?.Asset);
        Assert.Equal(2, dialog.SelectedAsset?.ProductGroup.MissingCount);
    }

    [Fact]
    public async Task Activate_WithNothingMissing_ShowsAllFound()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult());

        await dialog.Activate();

        Assert.True(dialog.IsAllFound);
        Assert.False(dialog.HasMissing);
        Assert.Null(dialog.SelectedAsset);
    }

    [Fact]
    public async Task ShowStatus_OnlyListsAssetsWithThatReason()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy, _gantry, _oak));
        await dialog.Activate();

        dialog.ShowStatusCommand.Execute(MissingAssetFilter.FileMissing);

        Assert.Equal([_oak], dialog.Assets.Select(item => item.Asset));
        Assert.True(dialog.IsShowingFileMissing);
        Assert.Equal(string.Format(Strings.asset_check_showing.CurrentValue, 1, 3), dialog.ShowingText);
    }

    [Fact]
    public async Task SearchTerm_FiltersByBlueprintId()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy, _gantry, _oak));
        await dialog.Activate();

        dialog.SearchTerm = "GANTRY";

        Assert.Equal([_gantry], dialog.Assets.Select(item => item.Asset));
    }

    [Fact]
    public async Task CopySelectedRows_CopiesTabSeparatedRowsInListOrder()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy, _gantry, _oak));
        await dialog.Activate();

        dialog.SelectedAssets.Add(dialog.Assets[2]);
        dialog.SelectedAssets.Add(dialog.Assets[0]);
        await dialog.CopySelectedRowsCommand.ExecuteAsync(null);

        var notInstalled = Strings.missing_asset_not_installed.CurrentValue;
        var fileMissing = Strings.missing_asset_file_missing.CurrentValue;
        var canopyRow = $"{notInstalled}\tRSC\tECMLNorth\tScenery\\Canopy.xml\n";
        var oakRow = $"{fileMissing}\tAP\tTrees\tScenery\\Oak.xml\n";

        await _clipboard.Received(1).SetText(canopyRow + oakRow);
        Assert.Equal(string.Format(Strings.asset_check_rows_copied.CurrentValue, 2), dialog.Notice);
    }

    [Fact]
    public async Task CopySelectedRows_IsDisabledWithoutASelection()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy));
        await dialog.Activate();

        Assert.False(dialog.CopySelectedRowsCommand.CanExecute(null));

        dialog.SelectedAssets.Add(dialog.Assets[0]);

        Assert.True(dialog.CopySelectedRowsCommand.CanExecute(null));
    }

    [Fact]
    public async Task CopyField_CopiesTheValue()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy));
        await dialog.Activate();

        await dialog.CopyFieldCommand.ExecuteAsync(@"Scenery\Canopy.xml");

        await _clipboard.Received(1).SetText(@"Scenery\Canopy.xml");
    }

    [Fact]
    public async Task SearchWeb_SearchesForTheProduct()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy));
        await dialog.Activate();

        dialog.SearchWebCommand.Execute(null);

        _launcher.Received(1).OpenUri("https://duckduckgo.com/?q=Train%20Simulator%20RSC%20ECMLNorth");
    }

    [Fact]
    public async Task ViewOnSteam_OpensTheStorePageOfTheAddOnThatShipsTheProduct()
    {
        var onSteam = _canopy with { Origin = SteamAddOn(222634, "East Coast Main Line North") };
        var dialog = CreateDialog(TestData.AssetCheckResult(onSteam));
        await dialog.Activate();

        dialog.ViewOnSteamCommand.Execute(null);

        var hint = string.Format(Strings.missing_asset_steam_hint.CurrentValue, "East Coast Main Line North");

        _launcher.Received(1).OpenUri("steam://store/222634");
        Assert.True(dialog.SelectedAsset!.HasSteamPage);
        Assert.Equal("East Coast Main Line North", dialog.SelectedAsset.SteamAddOnName);
        Assert.Equal("https://store.steampowered.com/app/222634/", dialog.SelectedAsset.SteamWebUrl);
        Assert.EndsWith(hint, dialog.SelectedAsset.Explanation);
    }

    [Fact]
    public async Task ViewOnSteam_IsUnavailableForProductsTheDlcListDoesNotName()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy));
        await dialog.Activate();

        Assert.False(dialog.ViewOnSteamCommand.CanExecute(null));
        Assert.False(dialog.SelectedAsset!.HasSteamPage);
        Assert.DoesNotContain(Strings.missing_asset_steam_hint.CurrentValue[..10], dialog.SelectedAsset.Explanation);
    }

    [Fact]
    public async Task SteamAddOnWithoutATitle_IsNamedByItsAppId()
    {
        var onSteam = _canopy with { Origin = SteamAddOn(222634, title: null) };
        var dialog = CreateDialog(TestData.AssetCheckResult(onSteam));
        await dialog.Activate();

        var tooltip = string.Format(Strings.source_dlc_tooltip.CurrentValue, 222634);

        Assert.Equal(tooltip, dialog.SelectedAsset!.SteamAddOnName);
    }

    private static ContentOrigin SteamAddOn(int appId, string? title)
    {
        return ContentOrigin.FromDlc(new SteamAddOn(appId, title));
    }

    [Fact]
    public async Task Export_PassesAllFilteredAndSelectedRowsAndShowsTheOutcome()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy, _gantry, _oak));
        await dialog.Activate();
        dialog.ShowStatusCommand.Execute(MissingAssetFilter.ProductNotInstalled);
        dialog.SelectedAssets.Add(dialog.Assets[1]);

        AssetReportSource? source = null;
        _dialogs
            .Create<ExportAssetReportViewModel>(Arg.Any<object[]>())
            .Returns(call =>
            {
                source = (AssetReportSource)call.Arg<object[]>()[0];

                return new ExportAssetReportViewModel(source, _clipboard, Substitute.For<IStoragePickerService>());
            });
        _dialogs.Show(Arg.Any<ExportAssetReportViewModel>()).Returns("Report saved");

        await dialog.ExportCommand.ExecuteAsync(null);

        Assert.NotNull(source);
        Assert.Equal([_canopy, _gantry, _oak], source.All.Select(item => item.Asset));
        Assert.Equal([_canopy, _gantry], source.Filtered.Select(item => item.Asset));
        Assert.Equal([_gantry], source.Selected.Select(item => item.Asset));
        Assert.Equal(_route.Name, source.Summary.RouteName);
        Assert.Equal("Report saved", dialog.Notice);
    }

    [Fact]
    public async Task ProductsDifferingOnlyInCase_AreOneProduct()
    {
        var lowerCase = NotInstalled(@"Scenery\Lamp.xml", "rsc", "ecmlnorth");
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy, lowerCase, _oak));

        await dialog.Activate();

        var labels = dialog.Assets.Select(item => item.ProductGroupLabel).Distinct().ToList();

        Assert.Equal(2, dialog.ProductsAffected);
        Assert.Equal(2, labels.Count);
        Assert.Equal(2, dialog.Assets[1].ProductGroup.MissingCount);
        Assert.Same(dialog.Assets[0].ProductGroup, dialog.Assets[1].ProductGroup);
    }

    [Fact]
    public async Task Filtering_UpdatesTheVisibleCountInGroupLabels()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy, _gantry, _oak));
        await dialog.Activate();

        dialog.SearchTerm = "gantry";

        var product = dialog.Assets[0].ProductGroup;

        Assert.Equal(1, product.VisibleCount);
        Assert.Equal(2, product.MissingCount);
    }

    [Fact]
    public async Task CopySelectedRows_FollowsTheGridSortOrder()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy, _gantry, _oak));
        await dialog.Activate();
        dialog.IsGroupedByProduct = false;
        var descending = DataGridSortDescription.FromPath(
            nameof(MissingAssetItem.BlueprintId),
            ListSortDirection.Descending);
        dialog.AssetsView.SortDescriptions.Add(descending);

        dialog.SelectedAssets.Add(dialog.Assets[0]);
        dialog.SelectedAssets.Add(dialog.Assets[2]);
        await dialog.CopyBlueprintIdsCommand.ExecuteAsync(null);

        await _clipboard.Received(1).SetText("Scenery\\Oak.xml\nScenery\\Canopy.xml");
    }

    [Fact]
    public async Task CheckAgain_ThatFails_LeavesNoStaleRows()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy, _gantry));
        await dialog.Activate();
        dialog.SelectedAssets.Add(dialog.Assets[0]);
        _assetCheck
            .CheckAssets(_route, Arg.Any<IProgress<AssetCheckProgress>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<RouteAssetCheckResult>(new IOException("Archive is locked")));

        await dialog.CheckAgainCommand.ExecuteAsync(null);

        Assert.Empty(dialog.Assets);
        Assert.Empty(dialog.SelectedAssets);
        Assert.Null(dialog.SelectedAsset);
        Assert.False(dialog.HasResult);
        Assert.False(dialog.CopyAllFieldsCommand.CanExecute(null));
        Assert.Equal("Archive is locked", dialog.Loading.ErrorMessage);
    }

    [Fact]
    public async Task CopyAllFields_CopiesEveryDetailOfTheSelectedAsset()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy));
        await dialog.Activate();

        await dialog.CopyAllFieldsCommand.ExecuteAsync(null);

        await _clipboard.Received(1).SetText(Arg.Is<string>(text =>
            text.Contains("RSC") && text.Contains("ECMLNorth") && text.Contains(@"Scenery\Canopy.xml")));
    }

    [Fact]
    public async Task OpenFolder_OpensADirectory()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy));
        await dialog.Activate();

        dialog.OpenFolderCommand.Execute(null);

        _launcher.Received(1).OpenDirectory(Arg.Any<string>());
    }

    [Fact]
    public async Task FullReport_OpensTheRoutesContentReportAndShowsTheOutcome()
    {
        var dialog = CreateDialog(TestData.AssetCheckResult(_canopy));
        await dialog.Activate();
        ContentReportTarget? target = null;
        _dialogs
            .Create<ExportContentReportViewModel>(Arg.Any<object[]>())
            .Returns(call =>
            {
                target = (ContentReportTarget)call.Arg<object[]>()[0];

                return new ExportContentReportViewModel(
                    target,
                    Substitute.For<IContentReportService>(),
                    _clipboard,
                    Substitute.For<IStoragePickerService>());
            });
        _dialogs.Show(Arg.Any<ExportContentReportViewModel>()).Returns("Report saved");

        await dialog.FullReportCommand.ExecuteAsync(null);

        Assert.Equal(new ContentReportTarget(_route, null), target);
        Assert.Equal("Report saved", dialog.Notice);
    }
}
