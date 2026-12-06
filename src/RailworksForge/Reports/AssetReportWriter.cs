using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

using RailworksForge.Core.Routes;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

using static RailworksForge.Reports.ReportTableWriter;

namespace RailworksForge.Reports;

public enum AssetReportFormat
{
    Csv,
    Json,
    Markdown,
    PlainText,
    TabSeparated,
}

[Flags]
public enum AssetReportColumns
{
    None = 0,
    Status = 1,
    Provider = 2,
    Product = 4,
    BlueprintId = 8,
    ExpectedPath = 16,
    RouteFileCount = 32,
    SteamPage = 64,
    Default = Status | Provider | Product | BlueprintId,
    ProductColumns = Status | Provider | Product | SteamPage,
}

public sealed record AssetReportSummary
{
    public required string RouteName { get; init; }

    public required DateTimeOffset CheckedAt { get; init; }

    public required int FilesRead { get; init; }

    public required int BlueprintCount { get; init; }

    public required int MissingCount { get; init; }
}

public sealed record AssetReportOptions
{
    public AssetReportFormat Format { get; init; } = AssetReportFormat.Csv;

    public AssetReportColumns Columns { get; init; } = AssetReportColumns.Default;

    public bool IsByProduct { get; init; }

    public bool IncludeSummary { get; init; } = true;

    public bool IncludeColumnHeaders { get; init; } = true;
}

public static class AssetReportWriter
{
    private static readonly List<ColumnDefinition> BlueprintColumns =
    [
        Column(AssetReportColumns.Status, () => Strings.report_status.CurrentValue, "status", StatusCell),
        Column(AssetReportColumns.Provider, () => Strings.provider.CurrentValue, "provider", ProviderCell),
        Column(AssetReportColumns.Product, () => Strings.product.CurrentValue, "product", ProductCell),
        Column(AssetReportColumns.BlueprintId, () => Strings.blueprint_id.CurrentValue, "blueprintId", BlueprintIdCell),
        Column(
            AssetReportColumns.ExpectedPath,
            () => Strings.report_expected_path.CurrentValue,
            "expectedPath",
            PathCell),
        Column(
            AssetReportColumns.RouteFileCount,
            () => Strings.report_route_files.CurrentValue,
            "routeFileCount",
            FileCountCell),
        Column(AssetReportColumns.SteamPage, () => Strings.report_steam_page.CurrentValue, "steamPage", SteamPageCell),
    ];

    public static string Write(
        AssetReportSummary summary,
        IReadOnlyList<MissingAssetItem> items,
        AssetReportOptions options)
    {
        var table = options.IsByProduct
            ? BuildProductTable(items, options.Columns)
            : BuildBlueprintTable(items, options.Columns);

        return options.Format switch
        {
            AssetReportFormat.Json => WriteJson(summary, table, options),
            AssetReportFormat.Markdown => WriteMarkdown(summary, table, options),
            AssetReportFormat.PlainText => WritePlainText(summary, table, options),
            AssetReportFormat.TabSeparated => WriteDelimited(summary, table, options, '\t'),
            _ => WriteDelimited(summary, table, options, ','),
        };
    }

    public static AssetReportColumns GetWrittenColumns(AssetReportOptions options)
    {
        var productColumns = options.Columns & AssetReportColumns.ProductColumns;

        return options.IsByProduct ? productColumns : options.Columns;
    }

    public static string GetFileExtension(AssetReportFormat format)
    {
        return format switch
        {
            AssetReportFormat.Json => "json",
            AssetReportFormat.Markdown => "md",
            AssetReportFormat.PlainText => "txt",
            AssetReportFormat.TabSeparated => "tsv",
            _ => "csv",
        };
    }

    private static ReportTable BuildBlueprintTable(IReadOnlyList<MissingAssetItem> items, AssetReportColumns columns)
    {
        var definitions = BlueprintColumns.Where(column => columns.HasFlag(column.Flag)).ToList();
        var headers = definitions.Select(ToHeader).ToList();
        var rows = items.Select(item => definitions.Select(column => column.Cell(item)).ToArray()).ToList();

        return new ReportTable(headers, rows);
    }

    private static ReportTable BuildProductTable(IReadOnlyList<MissingAssetItem> items, AssetReportColumns columns)
    {
        var productColumns = columns & AssetReportColumns.ProductColumns;
        var definitions = BlueprintColumns.Where(column => productColumns.HasFlag(column.Flag)).ToList();
        var countHeader = new ReportHeader(Strings.report_missing_count.CurrentValue, "missingCount", IsNumeric: true);
        var headers = definitions.Select(ToHeader).Append(countHeader).ToList();

        var products = items.GroupBy(item => item.ProductGroup);
        var rows = products
            .Select(product =>
            {
                var first = product.First();
                var productCells = definitions.Select(column => column.Cell(first));
                var countCell = NumberCell(product.Count());

                return productCells.Append(countCell).ToArray();
            })
            .ToList();

        return new ReportTable(headers, rows);
    }

    private static ColumnDefinition Column(
        AssetReportColumns flag,
        Func<string> label,
        string key,
        Func<MissingAssetItem, ReportCell> cell)
    {
        return new ColumnDefinition
        {
            Flag = flag,
            Label = label,
            Key = key,
            Cell = cell,
        };
    }

    private static ReportCell StatusCell(MissingAssetItem item)
    {
        var code = item.Reason is MissingAssetReason.ProductNotInstalled ? "productNotInstalled" : "fileMissing";

        return new ReportCell { Display = item.StatusText, Code = code };
    }

    private static ReportCell ProviderCell(MissingAssetItem item)
    {
        return TextCell(item.Provider);
    }

    private static ReportCell ProductCell(MissingAssetItem item)
    {
        return TextCell(item.Product);
    }

    private static ReportCell BlueprintIdCell(MissingAssetItem item)
    {
        return CodeCell(item.BlueprintId);
    }

    private static ReportCell PathCell(MissingAssetItem item)
    {
        return CodeCell(item.ExpectedPath);
    }

    private static ReportCell SteamPageCell(MissingAssetItem item)
    {
        return TextCell(item.SteamWebUrl ?? string.Empty);
    }

    private static ReportCell FileCountCell(MissingAssetItem item)
    {
        return NumberCell(item.RouteFileCount);
    }

    private static ReportHeader ToHeader(ColumnDefinition column)
    {
        var isNumeric = column.Flag is AssetReportColumns.RouteFileCount;

        return new ReportHeader(column.Label(), column.Key, isNumeric);
    }

    private static List<string> GetSummaryLines(AssetReportSummary summary, ReportTable table)
    {
        var checkedAt = summary.CheckedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        List<string> lines =
        [
            string.Format(Strings.report_route.CurrentValue, summary.RouteName),
            string.Format(Strings.report_checked.CurrentValue, checkedAt),
            string.Format(Strings.report_files_read.CurrentValue, summary.FilesRead),
            string.Format(Strings.report_blueprints.CurrentValue, summary.BlueprintCount),
            string.Format(Strings.report_missing.CurrentValue, summary.MissingCount),
        ];

        var isSubset = table.Rows.Count != summary.MissingCount;

        if (isSubset)
        {
            lines.Add(string.Format(Strings.report_rows.CurrentValue, table.Rows.Count));
        }

        return lines;
    }

    private static string WriteDelimited(
        AssetReportSummary summary,
        ReportTable table,
        AssetReportOptions options,
        char delimiter)
    {
        var builder = new StringBuilder();

        if (options.IncludeSummary)
        {
            builder.Append("# ").Append(Strings.report_title.CurrentValue).Append(NewLine);

            foreach (var line in GetSummaryLines(summary, table))
            {
                builder.Append("# ").Append(line).Append(NewLine);
            }
        }

        AppendDelimitedTable(builder, table, options.IncludeColumnHeaders, delimiter);

        return builder.ToString();
    }

    private static string WriteMarkdown(AssetReportSummary summary, ReportTable table, AssetReportOptions options)
    {
        var builder = new StringBuilder();

        if (options.IncludeSummary)
        {
            var title = EscapeMarkdown(Strings.report_title.CurrentValue);

            builder.Append("# ").Append(title).Append(NewLine).Append(NewLine);

            foreach (var line in GetSummaryLines(summary, table))
            {
                builder.Append("- ").Append(EscapeMarkdown(line)).Append(NewLine);
            }

            builder.Append(NewLine);
        }

        AppendMarkdownTable(builder, table);

        return builder.ToString();
    }

    private static string WritePlainText(AssetReportSummary summary, ReportTable table, AssetReportOptions options)
    {
        var builder = new StringBuilder();

        if (options.IncludeSummary)
        {
            builder.Append(Strings.report_title.CurrentValue).Append(NewLine);

            foreach (var line in GetSummaryLines(summary, table))
            {
                builder.Append(line).Append(NewLine);
            }

            builder.Append(NewLine);
        }

        var widths = GetColumnWidths(table);

        AppendPaddedHeader(builder, table, widths);

        foreach (var row in table.Rows)
        {
            AppendPaddedRow(builder, row, widths);
        }

        return builder.ToString();
    }

    private static string WriteJson(AssetReportSummary summary, ReportTable table, AssetReportOptions options)
    {
        return ReportTableWriter.WriteJson(writer => WriteJsonReport(writer, summary, table, options));
    }

    private static void WriteJsonReport(
        Utf8JsonWriter writer,
        AssetReportSummary summary,
        ReportTable table,
        AssetReportOptions options)
    {
        writer.WriteStartObject();

        if (options.IncludeSummary)
        {
            writer.WriteString("route", summary.RouteName);
            writer.WriteString("checkedAt", summary.CheckedAt);
            writer.WriteNumber("filesRead", summary.FilesRead);
            writer.WriteNumber("blueprintCount", summary.BlueprintCount);
            writer.WriteNumber("missingCount", summary.MissingCount);
            writer.WriteNumber("rowCount", table.Rows.Count);
        }

        var arrayName = options.IsByProduct ? "products" : "missing";

        writer.WriteStartArray(arrayName);

        foreach (var row in table.Rows)
        {
            writer.WriteStartObject();

            for (var index = 0; index < row.Length; index++)
            {
                WriteJsonCell(writer, table.Headers[index].Key, row[index]);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private sealed record ColumnDefinition
    {
        public required AssetReportColumns Flag { get; init; }

        public required Func<string> Label { get; init; }

        public required string Key { get; init; }

        public required Func<MissingAssetItem, ReportCell> Cell { get; init; }
    }
}
