using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;

using Echoes;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;
using RailworksForge.Core.ContentReports;
using RailworksForge.Translations;

using static RailworksForge.Reports.ReportTableWriter;

namespace RailworksForge.Reports;

public static class ContentReportWriter
{
    public const int SchemaVersion = 1;

    private const string DetailIndent = "    ";

    private static readonly ContentReportColumns[] ColumnOrder =
    [
        ContentReportColumns.Status,
        ContentReportColumns.Product,
        ContentReportColumns.Source,
        ContentReportColumns.StorePage,
        ContentReportColumns.BlueprintsUsed,
        ContentReportColumns.Missing,
        ContentReportColumns.UsedBy,
        ContentReportColumns.ProductFolder,
    ];

    public static string Write(ContentReport report, ContentReportOptions options)
    {
        var prepared = Prepare(report, options);

        return options.Format switch
        {
            ContentReportFormat.Csv => WriteCsv(prepared),
            ContentReportFormat.Json => WriteJson(prepared),
            ContentReportFormat.PlainText => WritePlainText(prepared),
            _ => WriteMarkdown(prepared),
        };
    }

    public static ContentReportCounts GetCounts(ContentReport report, ContentReportOptions options)
    {
        return Prepare(report, options).Counts;
    }

    public static string GetFileExtension(ContentReportFormat format)
    {
        return format switch
        {
            ContentReportFormat.Csv => "csv",
            ContentReportFormat.Json => "json",
            ContentReportFormat.PlainText => "txt",
            _ => "md",
        };
    }

    // The counts cover every product the chosen users place, base game aside when it is left out, so that listing
    // only the missing products still says how many are installed.
    private static PreparedReport Prepare(ContentReport report, ContentReportOptions options)
    {
        var isScenarioReport = report.Subject is ContentReportSubject.Scenario;
        var includeScenarios = isScenarioReport || options.IncludeScenarios;
        var narrowed = report.WithUsers(options.IncludeRouteScenery, includeScenarios);
        var listed = new List<ContentReportProduct>(narrowed.Products.Count);
        var products = 0;
        var notInstalled = 0;
        var partlyInstalled = 0;
        var installed = 0;
        var blueprints = 0;

        foreach (var product in narrowed.Products)
        {
            var isLeftOut = options.LeaveOutBaseGame && product.IsBaseGame;

            if (isLeftOut)
            {
                continue;
            }

            products++;
            blueprints += product.BlueprintCount;

            switch (product.Status)
            {
                case ProductStatus.NotInstalled:
                    notInstalled++;
                    break;
                case ProductStatus.PartlyInstalled:
                    partlyInstalled++;
                    break;
                default:
                    installed++;
                    break;
            }

            var isFilteredOut = options.ProductFilter is ContentProductFilter.OnlyMissing && !product.IsMissingContent;

            if (!isFilteredOut)
            {
                listed.Add(product);
            }
        }

        var counts = new ContentReportCounts
        {
            Products = products,
            NotInstalled = notInstalled,
            PartlyInstalled = partlyInstalled,
            Installed = installed,
            Blueprints = blueprints,
            Listed = listed.Count,
        };
        var errors = includeScenarios ? narrowed.Errors : [];
        var unreadableRouteFiles = options.IncludeRouteScenery ? narrowed.UnreadableRouteFiles : [];

        return new PreparedReport
        {
            Report = narrowed,
            Options = options,
            Products = listed,
            Counts = counts,
            IncludeRouteScenery = options.IncludeRouteScenery,
            IncludeScenarios = includeScenarios,
            Errors = errors,
            UnreadableRouteFiles = unreadableRouteFiles,
        };
    }

    private static string GetTitle(ContentReport report)
    {
        if (report.Subject is ContentReportSubject.Scenario)
        {
            var scenarioTitle = Strings.content_report_title_scenario.CurrentValue;

            return string.Format(scenarioTitle, report.ScenarioName, report.RouteName);
        }

        return string.Format(Strings.content_report_title_route.CurrentValue, report.RouteName);
    }

    private static List<string> GetSummaryLines(PreparedReport prepared)
    {
        var report = prepared.Report;
        var counts = prepared.Counts;
        var createdAt = report.CreatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        var lines = new List<string> { string.Format(Strings.content_report_created.CurrentValue, createdAt) };
        var hasAppVersion = prepared.Options.AppVersion.Length > 0;

        if (hasAppVersion)
        {
            lines.Add(string.Format(Strings.content_report_app_version.CurrentValue, prepared.Options.AppVersion));
        }

        var showsRouteFiles = prepared.IncludeRouteScenery && report.RouteFilesRead > 0;

        if (showsRouteFiles)
        {
            lines.Add(string.Format(Strings.content_report_read_route_files.CurrentValue, report.RouteFilesRead));
        }

        if (report.Subject is ContentReportSubject.Scenario)
        {
            lines.Add(Strings.content_report_read_scenario.CurrentValue);
        }
        else if (prepared.IncludeScenarios)
        {
            lines.Add(string.Format(Strings.content_report_read_scenarios.CurrentValue, report.ScenariosRead));
        }

        if (prepared.Errors.Count > 0)
        {
            var unreadable = Strings.content_report_unreadable_scenarios.CurrentValue;

            lines.Add(string.Format(unreadable, prepared.Errors.Count));
        }

        if (prepared.UnreadableRouteFiles.Count > 0)
        {
            var unreadableFiles = Strings.content_report_unreadable_route_files.CurrentValue;

            lines.Add(string.Format(unreadableFiles, prepared.UnreadableRouteFiles.Count));
        }

        var productCounts = string.Format(
            Strings.content_report_product_counts.CurrentValue,
            counts.Products,
            counts.NotInstalled,
            counts.PartlyInstalled,
            counts.Installed);

        lines.Add(productCounts);
        lines.Add(string.Format(Strings.content_report_blueprints.CurrentValue, counts.Blueprints));

        var isSubset = counts.Listed != counts.Products;

        if (isSubset)
        {
            lines.Add(string.Format(Strings.content_report_products_listed.CurrentValue, counts.Listed));
        }

        return lines;
    }

    private static List<string> GetErrorLines(PreparedReport prepared)
    {
        var lines = new List<string>(prepared.Errors.Count + prepared.UnreadableRouteFiles.Count);

        foreach (var error in prepared.Errors)
        {
            lines.Add($"{error.ScenarioName}: {error.Message}");
        }

        foreach (var file in prepared.UnreadableRouteFiles)
        {
            lines.Add($"{file.Path}: {file.Message}");
        }

        return lines;
    }

    private static List<ContentReportColumns> GetColumns(ContentReportOptions options)
    {
        var columns = new List<ContentReportColumns>(ColumnOrder.Length);

        foreach (var column in ColumnOrder)
        {
            if (options.Columns.HasFlag(column))
            {
                columns.Add(column);
            }
        }

        return columns;
    }

    private static ReportHeader GetHeader(ContentReportColumns column)
    {
        return column switch
        {
            ContentReportColumns.Status => new ReportHeader(Strings.report_status.CurrentValue, "status"),
            ContentReportColumns.Product => new ReportHeader(Strings.product.CurrentValue, "product"),
            ContentReportColumns.Source => new ReportHeader(Strings.source.CurrentValue, "source"),
            ContentReportColumns.StorePage => new ReportHeader(
                Strings.content_report_column_store_page.CurrentValue,
                "storePage"),
            ContentReportColumns.BlueprintsUsed => new ReportHeader(
                Strings.content_report_column_blueprints.CurrentValue,
                "blueprintCount",
                IsNumeric: true),
            ContentReportColumns.Missing => new ReportHeader(
                Strings.content_report_column_missing.CurrentValue,
                "missingCount",
                IsNumeric: true),
            ContentReportColumns.UsedBy => new ReportHeader(
                Strings.content_report_column_used_by.CurrentValue,
                "usedBy"),
            _ => new ReportHeader(Strings.content_report_column_product_folder.CurrentValue, "productFolder"),
        };
    }

    private static ReportCell GetCell(ContentReportColumns column, ContentReportProduct product, CellContext context)
    {
        return column switch
        {
            ContentReportColumns.Status => StatusCell(product, context),
            ContentReportColumns.Product => CodeCell(FormatProduct(product.Product)),
            ContentReportColumns.Source => TextCell(GetSourceText(product)),
            ContentReportColumns.StorePage => StorePageCell(product, context),
            ContentReportColumns.BlueprintsUsed => NumberCell(product.BlueprintCount),
            ContentReportColumns.Missing => NumberCell(product.MissingBlueprints.Count),
            ContentReportColumns.UsedBy => UsedByCell(product, context),
            _ => CodeCell(FormatProductFolder(product.Product)),
        };
    }

    private static ReportCell StatusCell(ContentReportProduct product, CellContext context)
    {
        var status = GetStatusText(product.Status);
        var display = context.UppercaseStatus ? status.ToUpper(TranslationProvider.Culture) : status;

        return TextCell(display);
    }

    private static ReportCell StorePageCell(ContentReportProduct product, CellContext context)
    {
        var url = product.Origin.SteamWebUrl;

        if (url is null)
        {
            return TextCell(string.Empty);
        }

        if (context.MarkdownLinks is not { } links)
        {
            return TextCell(url);
        }

        var linkId = links.GetId(url);
        var label = EscapeMarkdown(Strings.report_steam_page.CurrentValue);

        return new ReportCell { Display = url, Markdown = $"[{label}][{linkId}]" };
    }

    private static ReportCell UsedByCell(ContentReportProduct product, CellContext context)
    {
        var usedBy = context.ListEveryUser ? JoinUserNames(product.UsedBy) : SummariseUsers(product, context.Subject);

        return TextCell(usedBy);
    }

    private static string JoinUserNames(IReadOnlyList<ContentUser> users)
    {
        var names = new string[users.Count];

        for (var index = 0; index < names.Length; index++)
        {
            names[index] = GetUserName(users[index]);
        }

        return string.Join("; ", names);
    }

    private static string SummariseUsers(ContentReportProduct product, ContentReportSubject subject)
    {
        var usesRouteScenery = false;
        var scenarioCount = 0;

        foreach (var user in product.UsedBy)
        {
            if (user.Kind is ContentUserKind.RouteScenery)
            {
                usesRouteScenery = true;
            }
            else
            {
                scenarioCount++;
            }
        }

        var parts = new List<string>(2);

        if (usesRouteScenery)
        {
            parts.Add(Strings.content_report_used_by_route_scenery.CurrentValue);
        }

        if (scenarioCount > 0)
        {
            parts.Add(GetScenarioCountText(scenarioCount, subject));
        }

        return string.Join(", ", parts);
    }

    private static string GetScenarioCountText(int scenarioCount, ContentReportSubject subject)
    {
        if (subject is ContentReportSubject.Scenario)
        {
            return Strings.content_report_used_by_this_scenario.CurrentValue;
        }

        if (scenarioCount is 1)
        {
            return Strings.content_report_used_by_one_scenario.CurrentValue;
        }

        return string.Format(Strings.content_report_used_by_scenarios.CurrentValue, scenarioCount);
    }

    private static string GetUserName(ContentUser user)
    {
        return user.Kind is ContentUserKind.RouteScenery
            ? Strings.content_report_route_scenery.CurrentValue
            : user.Name;
    }

    private static string GetStatusText(ProductStatus status)
    {
        return status switch
        {
            ProductStatus.NotInstalled => Strings.content_report_status_not_installed.CurrentValue,
            ProductStatus.PartlyInstalled => Strings.content_report_status_partly_installed.CurrentValue,
            _ => Strings.content_report_status_installed.CurrentValue,
        };
    }

    private static string GetStatusCode(ProductStatus status)
    {
        return status switch
        {
            ProductStatus.NotInstalled => "notInstalled",
            ProductStatus.PartlyInstalled => "partlyInstalled",
            _ => "installed",
        };
    }

    private static string GetSourceKind(ContentReportProduct product)
    {
        return product.Origin.Source switch
        {
            ContentSource.Dlc => "dlc",
            ContentSource.Workshop => "workshop",
            _ when product.IsBaseGame => "baseGame",
            _ => "unknown",
        };
    }

    private static string GetSourceText(ContentReportProduct product)
    {
        var origin = product.Origin;

        return origin.Source switch
        {
            ContentSource.Dlc when origin.Title is { Length: > 0 } title => title,
            ContentSource.Dlc when origin.SteamAppId is { } appId => string.Format(
                Strings.content_report_source_steam_dlc.CurrentValue,
                appId),
            ContentSource.Dlc => Strings.content_report_source_steam_dlc_unlisted.CurrentValue,
            ContentSource.Workshop => Strings.content_report_source_workshop.CurrentValue,
            _ when product.IsBaseGame => Strings.content_report_source_base_game.CurrentValue,
            _ => Strings.content_report_source_unknown.CurrentValue,
        };
    }

    private static string FormatProduct(ProductId product)
    {
        return $@"{product.Provider}\{product.Product}";
    }

    // Relative to the game folder, so a report posted for help doesn't show where the user installed the game.
    private static string FormatProductFolder(ProductId product)
    {
        return $@"Assets\{product.Provider}\{product.Product}";
    }

    private static ReportTable BuildProductTable(PreparedReport prepared, CellContext context)
    {
        var columns = GetColumns(prepared.Options);
        var headers = new List<ReportHeader>(columns.Count);
        var rows = new List<ReportCell[]>(prepared.Products.Count);

        foreach (var column in columns)
        {
            headers.Add(GetHeader(column));
        }

        var isMarkdown = context.MarkdownLinks is not null;

        foreach (var product in prepared.Products)
        {
            var row = new ReportCell[columns.Count];

            for (var index = 0; index < row.Length; index++)
            {
                var cell = GetCell(columns[index], product, context);

                row[index] = isMarkdown ? EscapeMarkdownTextCell(cell) : cell;
            }

            rows.Add(row);
        }

        return new ReportTable(headers, rows);
    }

    // Source titles and scenario names are free text that would otherwise start emphasis or links inside the table.
    private static ReportCell EscapeMarkdownTextCell(ReportCell cell)
    {
        var isPlainText = cell.Markdown is null && !cell.IsCode && cell.Count is null;

        return isPlainText ? cell with { Markdown = EscapeMarkdownText(cell.Display) } : cell;
    }

    private static string WriteCsv(PreparedReport prepared)
    {
        var builder = new StringBuilder();
        var options = prepared.Options;

        // Each summary line is one escaped cell, so a comma or quote in a route or scenario name can't split it.
        if (options.IncludeSummary)
        {
            AppendDelimitedRow(builder, [$"# {GetTitle(prepared.Report)}"], ',');

            foreach (var line in GetSummaryLines(prepared))
            {
                AppendDelimitedRow(builder, [$"# {line}"], ',');
            }
        }

        var listsEveryUser = options.Detail is ContentReportDetail.WithUsers;
        var context = new CellContext
        {
            Subject = prepared.Report.Subject,
            ListEveryUser = listsEveryUser,
        };
        var columnsWithUsers = options.Columns | ContentReportColumns.UsedBy;
        var csvColumns = listsEveryUser ? columnsWithUsers : options.Columns;
        var csvPrepared = prepared with { Options = options with { Columns = csvColumns } };
        var table = BuildProductTable(csvPrepared, context);
        var listsMissingBlueprints = options.Detail is not ContentReportDetail.ProductsOnly;

        if (listsMissingBlueprints)
        {
            table = SplitByMissingBlueprint(table, prepared.Products);
        }

        AppendDelimitedTable(builder, table, includeHeaders: true, ',');

        return builder.ToString();
    }

    // A spreadsheet can't nest rows, so each missing blueprint gets its own row with its product's cells repeated.
    private static ReportTable SplitByMissingBlueprint(ReportTable table, List<ContentReportProduct> products)
    {
        var blueprintHeader = new ReportHeader(
            Strings.content_report_column_missing_blueprint.CurrentValue,
            "missingBlueprint");
        var headers = new List<ReportHeader>(table.Headers) { blueprintHeader };
        var rows = new List<ReportCell[]>(table.Rows.Count);

        for (var productIndex = 0; productIndex < products.Count; productIndex++)
        {
            var productRow = table.Rows[productIndex];
            var missing = products[productIndex].MissingBlueprints;

            if (missing.Count is 0)
            {
                rows.Add(WithExtraCell(productRow, TextCell(string.Empty)));

                continue;
            }

            foreach (var blueprint in missing)
            {
                rows.Add(WithExtraCell(productRow, CodeCell(blueprint.BlueprintId)));
            }
        }

        return new ReportTable(headers, rows);
    }

    private static ReportCell[] WithExtraCell(ReportCell[] row, ReportCell cell)
    {
        var extended = new ReportCell[row.Length + 1];

        row.CopyTo(extended, 0);
        extended[row.Length] = cell;

        return extended;
    }

    private static string WriteMarkdown(PreparedReport prepared)
    {
        var builder = new StringBuilder();
        var options = prepared.Options;

        if (options.IncludeSummary)
        {
            builder.Append("# ").Append(EscapeMarkdownText(GetTitle(prepared.Report))).Append(NewLine).Append(NewLine);

            foreach (var line in GetSummaryLines(prepared))
            {
                builder.Append("- ").Append(EscapeMarkdownText(line)).Append(NewLine);
            }

            builder.Append(NewLine);
        }

        var links = new MarkdownLinks();
        var context = new CellContext
        {
            Subject = prepared.Report.Subject,
            MarkdownLinks = links,
        };
        var table = BuildProductTable(prepared, context);

        AppendMarkdownTable(builder, table);

        if (links.Urls.Count > 0)
        {
            builder.Append(NewLine);

            for (var index = 0; index < links.Urls.Count; index++)
            {
                builder.Append("[s").Append(index + 1).Append("]: ").Append(links.Urls[index]).Append(NewLine);
            }
        }

        var listsDetails = options.Detail is not ContentReportDetail.ProductsOnly;

        if (listsDetails)
        {
            AppendMarkdownDetails(builder, prepared);
        }

        var listsErrors = options.IncludeSummary && prepared.HasErrors;

        if (listsErrors)
        {
            builder.Append(NewLine).Append("## ").Append(EscapeMarkdownText(Strings.content_report_errors.CurrentValue));
            builder.Append(NewLine).Append(NewLine);

            foreach (var line in GetErrorLines(prepared))
            {
                builder.Append("- ").Append(EscapeMarkdownText(line)).Append(NewLine);
            }
        }

        return builder.ToString();
    }

    private static void AppendMarkdownDetails(StringBuilder builder, PreparedReport prepared)
    {
        var listsUsers = prepared.Options.Detail is ContentReportDetail.WithUsers;
        var hasWrittenHeading = false;

        foreach (var product in prepared.Products)
        {
            var hasMissing = product.MissingBlueprints.Count > 0;
            var hasUsers = listsUsers && product.UsedBy.Count > 0;

            var hasDetails = hasMissing || hasUsers;

            if (!hasDetails)
            {
                continue;
            }

            if (!hasWrittenHeading)
            {
                var detailsHeading = EscapeMarkdownText(Strings.content_report_details.CurrentValue);

                builder.Append(NewLine).Append("## ").Append(detailsHeading).Append(NewLine);
                hasWrittenHeading = true;
            }

            var productCode = FormatMarkdownCode(FormatProduct(product.Product));
            var status = EscapeMarkdownText(GetStatusText(product.Status));

            builder.Append(NewLine).Append("### ").Append(productCode).Append(" · ").Append(status).Append(NewLine);

            if (hasMissing)
            {
                var missingHeading = string.Format(
                    Strings.content_report_missing_blueprints.CurrentValue,
                    product.MissingBlueprints.Count);

                builder.Append(NewLine).Append("**").Append(EscapeMarkdownText(missingHeading)).Append("**");
                builder.Append(NewLine).Append(NewLine);

                foreach (var blueprint in product.MissingBlueprints)
                {
                    builder.Append("- ").Append(FormatMarkdownCode(blueprint.BlueprintId)).Append(NewLine);
                }
            }

            if (hasUsers)
            {
                var usersHeading = string.Format(
                    Strings.content_report_used_by_list.CurrentValue,
                    product.UsedBy.Count);

                builder.Append(NewLine).Append("**").Append(EscapeMarkdownText(usersHeading)).Append("**");
                builder.Append(NewLine).Append(NewLine);

                foreach (var user in product.UsedBy)
                {
                    builder.Append("- ").Append(EscapeMarkdownText(GetUserName(user))).Append(NewLine);
                }
            }
        }
    }

    private static string WritePlainText(PreparedReport prepared)
    {
        var builder = new StringBuilder();
        var options = prepared.Options;

        if (options.IncludeSummary)
        {
            builder.Append(GetTitle(prepared.Report)).Append(NewLine);

            foreach (var line in GetSummaryLines(prepared))
            {
                builder.Append(line).Append(NewLine);
            }

            builder.Append(NewLine);
        }

        var context = new CellContext
        {
            Subject = prepared.Report.Subject,
            UppercaseStatus = true,
        };
        var table = BuildProductTable(prepared, context);
        var widths = GetColumnWidths(table);
        var listsMissingBlueprints = options.Detail is not ContentReportDetail.ProductsOnly;
        var listsUsers = options.Detail is ContentReportDetail.WithUsers;

        AppendPaddedHeader(builder, table, widths);

        for (var index = 0; index < table.Rows.Count; index++)
        {
            var product = prepared.Products[index];

            AppendPaddedRow(builder, table.Rows[index], widths);

            if (listsMissingBlueprints)
            {
                AppendPlainTextDetails(builder, product, listsUsers);
            }
        }

        var listsErrors = options.IncludeSummary && prepared.HasErrors;

        if (listsErrors)
        {
            builder.Append(NewLine).Append(Strings.content_report_errors.CurrentValue).Append(NewLine);

            foreach (var line in GetErrorLines(prepared))
            {
                builder.Append(DetailIndent).Append(line).Append(NewLine);
            }
        }

        return builder.ToString();
    }

    private static void AppendPlainTextDetails(StringBuilder builder, ContentReportProduct product, bool listsUsers)
    {
        var hasMissing = product.MissingBlueprints.Count > 0;
        var hasUsers = listsUsers && product.UsedBy.Count > 0;

        if (hasMissing)
        {
            var missingHeading = string.Format(
                Strings.content_report_missing_blueprints.CurrentValue,
                product.MissingBlueprints.Count);

            builder.Append(DetailIndent).Append(missingHeading).Append(NewLine);

            foreach (var blueprint in product.MissingBlueprints)
            {
                builder.Append(DetailIndent).Append(DetailIndent).Append(blueprint.BlueprintId).Append(NewLine);
            }
        }

        if (hasUsers)
        {
            var usersHeading = string.Format(Strings.content_report_used_by_list.CurrentValue, product.UsedBy.Count);

            builder.Append(DetailIndent).Append(usersHeading).Append(NewLine);

            foreach (var user in product.UsedBy)
            {
                builder.Append(DetailIndent).Append(DetailIndent).Append(GetUserName(user)).Append(NewLine);
            }
        }

        if (hasMissing || hasUsers)
        {
            builder.Append(NewLine);
        }
    }

    // JSON keeps one schema whatever columns are picked, so tools can rely on its keys; only the detail level and the
    // summary option change what it holds.
    private static string WriteJson(PreparedReport prepared)
    {
        return ReportTableWriter.WriteJson(writer => WriteJsonReport(writer, prepared));
    }

    private static void WriteJsonReport(Utf8JsonWriter writer, PreparedReport prepared)
    {
        var report = prepared.Report;
        var options = prepared.Options;
        var subject = report.Subject is ContentReportSubject.Scenario ? "scenario" : "route";

        writer.WriteStartObject();
        writer.WriteNumber("schemaVersion", SchemaVersion);
        writer.WriteString("subject", subject);
        writer.WriteString("route", report.RouteName);
        writer.WriteString("scenario", report.ScenarioName);
        writer.WriteString("createdAt", report.CreatedAt);
        writer.WriteString("appVersion", options.AppVersion);

        if (options.IncludeSummary)
        {
            WriteJsonSummary(writer, prepared);
        }

        writer.WriteStartArray("products");

        foreach (var product in prepared.Products)
        {
            WriteJsonProduct(writer, product, options.Detail);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("errors");

        foreach (var error in prepared.Errors)
        {
            writer.WriteStartObject();
            writer.WriteString("scenarioId", error.ScenarioId);
            writer.WriteString("scenarioName", error.ScenarioName);
            writer.WriteString("message", error.Message);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("unreadableRouteFiles");

        foreach (var file in prepared.UnreadableRouteFiles)
        {
            writer.WriteStartObject();
            writer.WriteString("path", file.Path);
            writer.WriteString("message", file.Message);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteJsonSummary(Utf8JsonWriter writer, PreparedReport prepared)
    {
        var report = prepared.Report;
        var counts = prepared.Counts;
        var routeFilesRead = prepared.IncludeRouteScenery ? report.RouteFilesRead : 0;
        var scenariosRead = prepared.IncludeScenarios ? report.ScenariosRead : 0;

        writer.WriteStartObject("summary");
        writer.WriteBoolean("includesRouteScenery", prepared.IncludeRouteScenery);
        writer.WriteBoolean("includesScenarios", prepared.IncludeScenarios);
        writer.WriteNumber("routeFilesRead", routeFilesRead);
        writer.WriteNumber("scenariosRead", scenariosRead);
        writer.WriteNumber("products", counts.Products);
        writer.WriteNumber("notInstalled", counts.NotInstalled);
        writer.WriteNumber("partlyInstalled", counts.PartlyInstalled);
        writer.WriteNumber("installed", counts.Installed);
        writer.WriteNumber("blueprints", counts.Blueprints);
        writer.WriteNumber("listed", counts.Listed);
        writer.WriteEndObject();
    }

    private static void WriteJsonProduct(
        Utf8JsonWriter writer,
        ContentReportProduct product,
        ContentReportDetail detail)
    {
        var origin = product.Origin;

        writer.WriteStartObject();
        writer.WriteString("provider", product.Product.Provider);
        writer.WriteString("product", product.Product.Product);
        writer.WriteString("status", GetStatusCode(product.Status));
        writer.WriteStartObject("source");
        writer.WriteString("kind", GetSourceKind(product));
        writer.WriteString("title", origin.Title);
        WriteJsonNumberOrNull(writer, "steamAppId", origin.SteamAppId);
        WriteJsonNumberOrNull(writer, "workshopId", origin.WorkshopId);
        writer.WriteString("url", origin.SteamWebUrl);
        writer.WriteEndObject();
        writer.WriteBoolean("isBaseGame", product.IsBaseGame);
        writer.WriteNumber("blueprintCount", product.BlueprintCount);
        writer.WriteNumber("missingCount", product.MissingBlueprints.Count);

        var listsMissingBlueprints = detail is not ContentReportDetail.ProductsOnly;
        var listsUsers = detail is ContentReportDetail.WithUsers;

        if (listsMissingBlueprints)
        {
            writer.WriteStartArray("missingBlueprints");

            foreach (var blueprint in product.MissingBlueprints)
            {
                writer.WriteStringValue(blueprint.BlueprintId);
            }

            writer.WriteEndArray();
        }

        if (listsUsers)
        {
            WriteJsonUsers(writer, product.UsedBy);
        }

        writer.WriteEndObject();
    }

    private static void WriteJsonUsers(Utf8JsonWriter writer, IReadOnlyList<ContentUser> users)
    {
        writer.WriteStartArray("usedBy");

        foreach (var user in users)
        {
            var kind = user.Kind is ContentUserKind.RouteScenery ? "routeScenery" : "scenario";

            writer.WriteStartObject();
            writer.WriteString("kind", kind);
            writer.WriteString("id", user.Id);
            writer.WriteString("name", user.Name);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteJsonNumberOrNull(Utf8JsonWriter writer, string key, int? value)
    {
        if (value is { } number)
        {
            writer.WriteNumber(key, number);
        }
        else
        {
            writer.WriteNull(key);
        }
    }

    private static void WriteJsonNumberOrNull(Utf8JsonWriter writer, string key, ulong? value)
    {
        if (value is { } number)
        {
            writer.WriteNumber(key, number);
        }
        else
        {
            writer.WriteNull(key);
        }
    }

    private sealed record PreparedReport
    {
        public required ContentReport Report { get; init; }

        public required ContentReportOptions Options { get; init; }

        public required List<ContentReportProduct> Products { get; init; }

        public required ContentReportCounts Counts { get; init; }

        public required bool IncludeRouteScenery { get; init; }

        public required bool IncludeScenarios { get; init; }

        public required IReadOnlyList<ContentReportError> Errors { get; init; }

        public required IReadOnlyList<ContentReportFileError> UnreadableRouteFiles { get; init; }

        public bool HasErrors => Errors.Count > 0 || UnreadableRouteFiles.Count > 0;
    }

    private sealed record CellContext
    {
        public required ContentReportSubject Subject { get; init; }

        public bool UppercaseStatus { get; init; }

        public bool ListEveryUser { get; init; }

        public MarkdownLinks? MarkdownLinks { get; init; }
    }

    // Several products can come from one add-on, so they share one reference to its store page.
    private sealed class MarkdownLinks
    {
        private readonly Dictionary<string, string> _ids = new(StringComparer.Ordinal);

        public List<string> Urls { get; } = [];

        public string GetId(string url)
        {
            if (_ids.TryGetValue(url, out var id))
            {
                return id;
            }

            Urls.Add(url);

            var newId = $"s{Urls.Count}";

            _ids.Add(url, newId);

            return newId;
        }
    }
}
