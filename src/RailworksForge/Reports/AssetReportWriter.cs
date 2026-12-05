using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

using RailworksForge.Core.Routes;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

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
    private const string NewLine = "\n";

    private static readonly JsonWriterOptions JsonOptions = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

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

    // Spreadsheets run a cell that starts with one of these as a formula.
    private static readonly char[] FormulaPrefixes = ['=', '+', '-', '@'];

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
        var countHeader = new ReportHeader(Strings.report_missing_count.CurrentValue, "missingCount");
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

    private static ReportCell TextCell(string value)
    {
        return new ReportCell { Display = value };
    }

    private static ReportCell CodeCell(string value)
    {
        return new ReportCell { Display = value, IsCode = true };
    }

    private static ReportCell NumberCell(int value)
    {
        return new ReportCell { Display = value.ToString(CultureInfo.InvariantCulture), Count = value };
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
        return new ReportHeader(column.Label(), column.Key);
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

        if (options.IncludeColumnHeaders)
        {
            var headers = table.Headers.Select(header => header.Label);

            AppendDelimitedRow(builder, headers, delimiter);
        }

        foreach (var row in table.Rows)
        {
            AppendDelimitedRow(builder, row.Select(cell => cell.Display), delimiter);
        }

        return builder.ToString();
    }

    private static void AppendDelimitedRow(StringBuilder builder, IEnumerable<string> values, char delimiter)
    {
        var escaped = values.Select(value => EscapeDelimited(value, delimiter));

        builder.AppendJoin(delimiter, escaped).Append(NewLine);
    }

    private static string EscapeDelimited(string value, char delimiter)
    {
        var startsLikeFormula = value.Length > 0 && FormulaPrefixes.Contains(value[0]);
        var safeValue = startsLikeFormula ? $"'{value}" : value;
        var hasSpecialCharacters = safeValue.IndexOfAny([delimiter, '"', '\n', '\r']) >= 0;

        if (!hasSpecialCharacters)
        {
            return safeValue;
        }

        return $"\"{safeValue.Replace("\"", "\"\"")}\"";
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

        var headers = table.Headers.Select(header => EscapeMarkdown(header.Label));
        var dividers = table.Headers.Select(GetMarkdownDivider);

        builder.Append("| ").AppendJoin(" | ", headers).Append(" |").Append(NewLine);
        builder.Append("| ").AppendJoin(" | ", dividers).Append(" |").Append(NewLine);

        foreach (var row in table.Rows)
        {
            var cells = row.Select(FormatMarkdownCell);

            builder.Append("| ").AppendJoin(" | ", cells).Append(" |").Append(NewLine);
        }

        return builder.ToString();
    }

    private static string GetMarkdownDivider(ReportHeader header)
    {
        var isNumeric = header.Key is "routeFileCount" or "missingCount";

        return isNumeric ? "---:" : "---";
    }

    // Blueprint IDs and paths are full of backslashes, which Markdown would read as escapes, so they go in code spans
    // where only the table's pipe still needs escaping.
    private static string FormatMarkdownCell(ReportCell cell)
    {
        if (cell.IsCode)
        {
            return $"`{cell.Display.Replace("|", @"\|")}`";
        }

        return EscapeMarkdown(cell.Display);
    }

    private static string EscapeMarkdown(string value)
    {
        return value.Replace(@"\", @"\\").Replace("|", @"\|");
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

        var widths = table.Headers.Select((header, index) => GetColumnWidth(table, header, index)).ToArray();
        var headers = table.Headers.Select(header => header.Label).ToArray();
        var divider = widths.Select(width => new string('-', width)).ToArray();

        AppendPaddedRow(builder, headers, widths);
        AppendPaddedRow(builder, divider, widths);

        foreach (var row in table.Rows)
        {
            var values = row.Select(cell => cell.Display).ToArray();

            AppendPaddedRow(builder, values, widths);
        }

        return builder.ToString();
    }

    private static int GetColumnWidth(ReportTable table, ReportHeader header, int index)
    {
        var widestValue = table.Rows.Select(row => row[index].Display.Length).DefaultIfEmpty(0).Max();

        return Math.Max(widestValue, header.Label.Length);
    }

    private static void AppendPaddedRow(StringBuilder builder, string[] values, int[] widths)
    {
        var padded = values.Select((value, index) => value.PadRight(widths[index]));
        var line = string.Join("  ", padded).TrimEnd();

        builder.Append(line).Append(NewLine);
    }

    private static string WriteJson(AssetReportSummary summary, ReportTable table, AssetReportOptions options)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, JsonOptions))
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

        var json = Encoding.UTF8.GetString(stream.ToArray());

        return json + NewLine;
    }

    private static void WriteJsonCell(Utf8JsonWriter writer, string key, ReportCell cell)
    {
        if (cell.Count is { } count)
        {
            writer.WriteNumber(key, count);
        }
        else
        {
            writer.WriteString(key, cell.Code ?? cell.Display);
        }
    }

    private sealed record ReportHeader(string Label, string Key);

    private sealed record ReportTable(List<ReportHeader> Headers, List<ReportCell[]> Rows);

    private readonly record struct ReportCell
    {
        public required string Display { get; init; }

        public string? Code { get; init; }

        public int? Count { get; init; }

        public bool IsCode { get; init; }
    }

    private sealed record ColumnDefinition
    {
        public required AssetReportColumns Flag { get; init; }

        public required Func<string> Label { get; init; }

        public required string Key { get; init; }

        public required Func<MissingAssetItem, ReportCell> Cell { get; init; }
    }
}
