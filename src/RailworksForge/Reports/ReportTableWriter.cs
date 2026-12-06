using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace RailworksForge.Reports;

internal sealed record ReportHeader(string Label, string Key, bool IsNumeric = false);

internal sealed record ReportTable(List<ReportHeader> Headers, List<ReportCell[]> Rows);

internal readonly record struct ReportCell
{
    public required string Display { get; init; }

    public string? Code { get; init; }

    public int? Count { get; init; }

    public bool IsCode { get; init; }

    // Not escaped, unlike Display: it carries Markdown syntax such as a reference link that must survive.
    public string? Markdown { get; init; }
}

internal static class ReportTableWriter
{
    public const string NewLine = "\n";

    private static readonly JsonWriterOptions JsonOptions = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // Spreadsheets run a cell that starts with one of these as a formula.
    private static readonly char[] FormulaPrefixes = ['=', '+', '-', '@'];

    private static readonly SearchValues<char> MarkdownSpecialCharacters = SearchValues.Create(@"\`*_[]<>#|");

    public static ReportCell TextCell(string value)
    {
        return new ReportCell { Display = value };
    }

    public static ReportCell CodeCell(string value)
    {
        return new ReportCell { Display = value, IsCode = true };
    }

    public static ReportCell NumberCell(int value)
    {
        return new ReportCell { Display = value.ToString(CultureInfo.InvariantCulture), Count = value };
    }

    public static void AppendDelimitedTable(
        StringBuilder builder,
        ReportTable table,
        bool includeHeaders,
        char delimiter)
    {
        if (includeHeaders)
        {
            var headers = new string[table.Headers.Count];

            for (var index = 0; index < headers.Length; index++)
            {
                headers[index] = table.Headers[index].Label;
            }

            AppendDelimitedRow(builder, headers, delimiter);
        }

        foreach (var row in table.Rows)
        {
            var values = new string[row.Length];

            for (var index = 0; index < row.Length; index++)
            {
                values[index] = row[index].Display;
            }

            AppendDelimitedRow(builder, values, delimiter);
        }
    }

    public static void AppendDelimitedRow(StringBuilder builder, IReadOnlyList<string> values, char delimiter)
    {
        for (var index = 0; index < values.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(delimiter);
            }

            builder.Append(EscapeDelimited(values[index], delimiter));
        }

        builder.Append(NewLine);
    }

    public static string EscapeDelimited(string value, char delimiter)
    {
        var startsLikeFormula = value.Length > 0 && Array.IndexOf(FormulaPrefixes, value[0]) >= 0;
        var safeValue = startsLikeFormula ? $"'{value}" : value;
        var hasSpecialCharacters = safeValue.AsSpan().IndexOfAny([delimiter, '"', '\n', '\r']) >= 0;

        if (!hasSpecialCharacters)
        {
            return safeValue;
        }

        return $"\"{safeValue.Replace("\"", "\"\"")}\"";
    }

    public static void AppendMarkdownTable(StringBuilder builder, ReportTable table)
    {
        var headers = new string[table.Headers.Count];
        var dividers = new string[table.Headers.Count];

        for (var index = 0; index < headers.Length; index++)
        {
            var header = table.Headers[index];

            headers[index] = EscapeMarkdown(header.Label);
            dividers[index] = header.IsNumeric ? "---:" : "---";
        }

        AppendMarkdownRow(builder, headers);
        AppendMarkdownRow(builder, dividers);

        foreach (var row in table.Rows)
        {
            var cells = new string[row.Length];

            for (var index = 0; index < row.Length; index++)
            {
                cells[index] = FormatMarkdownCell(row[index]);
            }

            AppendMarkdownRow(builder, cells);
        }
    }

    private static void AppendMarkdownRow(StringBuilder builder, string[] cells)
    {
        builder.Append("| ").AppendJoin(" | ", cells).Append(" |").Append(NewLine);
    }

    // Blueprint IDs and paths are full of backslashes, which Markdown would read as escapes, so they go in code spans
    // where only the table's pipe still needs escaping.
    public static string FormatMarkdownCell(ReportCell cell)
    {
        if (cell.Markdown is { } markdown)
        {
            return markdown;
        }

        if (cell.IsCode)
        {
            return FormatMarkdownCode(cell.Display);
        }

        return EscapeMarkdown(cell.Display);
    }

    public static string FormatMarkdownCode(string value)
    {
        return $"`{value.Replace("|", @"\|")}`";
    }

    public static string EscapeMarkdown(string value)
    {
        return value.Replace(@"\", @"\\").Replace("|", @"\|");
    }

    // Outside a table, names can start emphasis, links, HTML or headings, so every character that could is escaped.
    public static string EscapeMarkdownText(string value)
    {
        var firstSpecial = value.AsSpan().IndexOfAny(MarkdownSpecialCharacters);

        if (firstSpecial < 0)
        {
            return value;
        }

        var builder = new StringBuilder(value.Length + 8);

        builder.Append(value, 0, firstSpecial);

        for (var index = firstSpecial; index < value.Length; index++)
        {
            var character = value[index];

            if (MarkdownSpecialCharacters.Contains(character))
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    public static int[] GetColumnWidths(ReportTable table)
    {
        var widths = new int[table.Headers.Count];

        for (var index = 0; index < widths.Length; index++)
        {
            widths[index] = table.Headers[index].Label.Length;
        }

        foreach (var row in table.Rows)
        {
            for (var index = 0; index < widths.Length; index++)
            {
                widths[index] = Math.Max(widths[index], row[index].Display.Length);
            }
        }

        return widths;
    }

    public static void AppendPaddedHeader(StringBuilder builder, ReportTable table, int[] widths)
    {
        var headers = new string[widths.Length];
        var divider = new string[widths.Length];

        for (var index = 0; index < widths.Length; index++)
        {
            headers[index] = table.Headers[index].Label;
            divider[index] = new string('-', widths[index]);
        }

        AppendPaddedRow(builder, headers, widths);
        AppendPaddedRow(builder, divider, widths);
    }

    public static void AppendPaddedRow(StringBuilder builder, ReportCell[] row, int[] widths)
    {
        var values = new string[row.Length];

        for (var index = 0; index < row.Length; index++)
        {
            values[index] = row[index].Display;
        }

        AppendPaddedRow(builder, values, widths);
    }

    public static void AppendPaddedRow(StringBuilder builder, string[] values, int[] widths)
    {
        var padded = new string[values.Length];

        for (var index = 0; index < values.Length; index++)
        {
            padded[index] = values[index].PadRight(widths[index]);
        }

        var line = string.Join("  ", padded).TrimEnd();

        builder.Append(line).Append(NewLine);
    }

    public static string WriteJson(Action<Utf8JsonWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, JsonOptions))
        {
            write(writer);
        }

        var json = Encoding.UTF8.GetString(stream.ToArray());

        return json + NewLine;
    }

    public static void WriteJsonCell(Utf8JsonWriter writer, string key, ReportCell cell)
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
}
