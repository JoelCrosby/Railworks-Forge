using RailworksForge.Core.Content;
using RailworksForge.Core.Routes;
using RailworksForge.Reports;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.Reports;

[Collection(GlobalStateCollection.Name)]
public class AssetReportWriterTests
{
    private static readonly AssetReportSummary Summary = new()
    {
        RouteName = "Settle | Carlisle",
        CheckedAt = new DateTimeOffset(2026, 12, 1, 14, 32, 0, TimeSpan.Zero),
        FilesRead = 120,
        BlueprintCount = 900,
        MissingCount = 2,
    };

    private static readonly List<MissingAssetItem> Items = MissingAssetItem.CreateAll(
    [
        TestData.MissingAsset(
            @"Scenery\Walls, Long.xml",
            MissingAssetReason.ProductNotInstalled,
            "RSC",
            "SettleCarlisle"),
        TestData.MissingAsset(@"Scenery\Oak ""Summer"".xml", MissingAssetReason.FileMissing, "AP", "Trees"),
    ]);

    [Fact]
    public void Csv_QuotesValuesWithCommasAndQuotes()
    {
        var options = new AssetReportOptions { IncludeSummary = false, Columns = AssetReportColumns.BlueprintId };

        var report = AssetReportWriter.Write(Summary, Items, options);

        var header = Strings.blueprint_id.CurrentValue;

        Assert.Equal($"{header}\n\"Scenery\\Walls, Long.xml\"\n\"Scenery\\Oak \"\"Summer\"\".xml\"\n", report);
    }

    [Fact]
    public void Csv_WithSummary_StartsWithCommentLines()
    {
        var report = AssetReportWriter.Write(Summary, Items, new AssetReportOptions());

        var lines = report.Split('\n');

        Assert.Equal($"# {Strings.report_title.CurrentValue}", lines[0]);
        Assert.Equal($"# {string.Format(Strings.report_checked.CurrentValue, "2026-12-01 14:32")}", lines[2]);
    }

    [Fact]
    public void Markdown_WritesATableAndEscapesPipes()
    {
        var options = new AssetReportOptions
        {
            Format = AssetReportFormat.Markdown,
            Columns = AssetReportColumns.Provider | AssetReportColumns.RouteFileCount,
        };

        var report = AssetReportWriter.Write(Summary, Items, options);

        Assert.Contains($"- {string.Format(Strings.report_route.CurrentValue, @"Settle \| Carlisle")}\n", report);
        Assert.Contains("| --- | ---: |\n| RSC | 2 |\n| AP | 2 |\n", report);
    }

    [Fact]
    public void PlainText_PadsColumnsToTheWidestValue()
    {
        var options = new AssetReportOptions
        {
            Format = AssetReportFormat.PlainText,
            Columns = AssetReportColumns.Provider | AssetReportColumns.Product,
            IncludeSummary = false,
        };

        var report = AssetReportWriter.Write(Summary, Items, options);

        var provider = Strings.provider.CurrentValue;
        var product = Strings.product.CurrentValue;
        var width = Math.Max(provider.Length, 3);
        var expectedFirstRow = $"{"RSC".PadRight(width)}  SettleCarlisle";

        Assert.Equal(expectedFirstRow, report.Split('\n')[2]);
        Assert.StartsWith($"{provider.PadRight(width)}  {product}", report);
    }

    [Fact]
    public void Json_UsesStableKeysAndStatusCodes()
    {
        var options = new AssetReportOptions
        {
            Format = AssetReportFormat.Json,
            Columns = AssetReportColumns.Status | AssetReportColumns.RouteFileCount,
        };

        var report = AssetReportWriter.Write(Summary, Items, options);

        Assert.Contains("\"route\": \"Settle | Carlisle\"", report);
        Assert.Contains("\"checkedAt\": \"2026-12-01T14:32:00+00:00\"", report);
        Assert.Contains("\"status\": \"productNotInstalled\"", report);
        Assert.Contains("\"status\": \"fileMissing\"", report);
        Assert.Contains("\"routeFileCount\": 2", report);
    }

    [Fact]
    public void ByProduct_CountsMissingBlueprintsPerProduct()
    {
        var options = new AssetReportOptions
        {
            Format = AssetReportFormat.Json,
            IsByProduct = true,
            IncludeSummary = false,
        };

        var report = AssetReportWriter.Write(Summary, Items, options);

        Assert.Contains("\"products\": [", report);
        Assert.Contains("\"missingCount\": 1", report);
        Assert.DoesNotContain("blueprintId", report);
    }

    [Fact]
    public void ByProduct_SteamPage_LinksTheStorePageOfEachProductTheDlcListNames()
    {
        var onSteam = TestData.MissingAsset(@"Scenery\Wall.xml", provider: "RSC", product: "SettleCarlisle") with
        {
            Origin = ContentOrigin.FromDlc(new SteamAddOn(222634, "Settle to Carlisle")),
        };
        var freeware = TestData.MissingAsset(@"Scenery\Oak.xml", provider: "AP", product: "Trees");
        var items = MissingAssetItem.CreateAll([onSteam, freeware]);
        var options = new AssetReportOptions
        {
            Format = AssetReportFormat.Csv,
            Columns = AssetReportColumns.Product | AssetReportColumns.SteamPage,
            IsByProduct = true,
            IncludeSummary = false,
            IncludeColumnHeaders = false,
        };

        var report = AssetReportWriter.Write(Summary, items, options);

        Assert.Equal("SettleCarlisle,https://store.steampowered.com/app/222634/,1\nTrees,,1\n", report);
    }

    [Fact]
    public void Markdown_PutsBlueprintIdsInCodeSpans()
    {
        var items = MissingAssetItem.CreateAll([TestData.MissingAsset(@"Scenery\_Shared\[00]|Thing.xml")]);
        var options = new AssetReportOptions
        {
            Format = AssetReportFormat.Markdown,
            Columns = AssetReportColumns.BlueprintId,
            IncludeSummary = false,
        };

        var report = AssetReportWriter.Write(Summary, items, options);

        Assert.Contains(@"| `Scenery\_Shared\[00]\|Thing.xml` |", report);
    }

    [Fact]
    public void Csv_NeutralisesValuesThatStartLikeFormulas()
    {
        var items = MissingAssetItem.CreateAll([TestData.MissingAsset(provider: "=HYPERLINK(1)")]);
        var options = new AssetReportOptions { IncludeSummary = false, Columns = AssetReportColumns.Provider };

        var report = AssetReportWriter.Write(Summary, items, options);

        Assert.EndsWith("\n'=HYPERLINK(1)\n", report);
    }

    [Fact]
    public void Summary_ForASubset_StatesHowManyRowsItHolds()
    {
        var options = new AssetReportOptions { Format = AssetReportFormat.PlainText };

        var report = AssetReportWriter.Write(Summary, Items.Take(1).ToList(), options);

        Assert.Contains(string.Format(Strings.report_missing.CurrentValue, 2), report);
        Assert.Contains(string.Format(Strings.report_rows.CurrentValue, 1), report);
    }

    [Fact]
    public void ByProduct_TreatsProductNamesCaseInsensitively()
    {
        var items = MissingAssetItem.CreateAll(
        [
            TestData.MissingAsset(@"Scenery\A.xml", provider: "RSC", product: "ECMLNorth"),
            TestData.MissingAsset(@"Scenery\B.xml", provider: "rsc", product: "ecmlnorth"),
        ]);
        var options = new AssetReportOptions { IsByProduct = true, IncludeSummary = false };

        var report = AssetReportWriter.Write(Summary, items, options);

        var lines = report.TrimEnd('\n').Split('\n');

        Assert.Equal(2, lines.Length);
        Assert.EndsWith(",RSC,ECMLNorth,2", lines[1]);
    }
}
