using System.Globalization;
using System.Text.Json;

using Echoes;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;
using RailworksForge.Core.ContentReports;
using RailworksForge.Reports;
using RailworksForge.Tests.Support;

namespace RailworksForge.Tests.Reports;

[Collection(GlobalStateCollection.Name)]
public sealed class ContentReportWriterTests : IDisposable
{
    private static readonly ContentUser RouteScenery = new(ContentUserKind.RouteScenery, "route-1", "Settle Carlisle");

    private static readonly ContentUser MorningExpress = new(
        ContentUserKind.Scenario,
        "scenario-1",
        "Morning | Express");

    private static readonly ContentUser NightRun = new(ContentUserKind.Scenario, "scenario-2", "=Night run");

    private const ContentReportColumns CountColumns = ContentReportColumns.Status
        | ContentReportColumns.Product
        | ContentReportColumns.BlueprintsUsed
        | ContentReportColumns.Missing
        | ContentReportColumns.UsedBy;

    private readonly CultureInfo _previousCulture = TranslationProvider.Culture;

    public ContentReportWriterTests()
    {
        TranslationProvider.SetCulture(CultureInfo.GetCultureInfo("en-GB"));
    }

    public void Dispose()
    {
        TranslationProvider.SetCulture(_previousCulture);
    }

    [Fact]
    public void Markdown_ProductsOnly_WritesATableWithReferenceLinksToStorePages()
    {
        var options = new ContentReportOptions { IncludeSummary = false };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expected = """
            | Status | Product | Source | Store page | Blueprints used | Missing |
            | --- | --- | --- | --- | ---: | ---: |
            | Not installed | `RSC\SettleCarlisle` | Settle to Carlisle | [Steam page][s1] | 3 | 3 |
            | Partly installed | `AP\Trees` | Workshop item | [Steam page][s2] | 4 | 1 |
            | Installed | `DTG\Class66` | Steam DLC 325981 | [Steam page][s3] | 2 | 0 |
            | Installed | `Kuju\RailSimulator` | Base game |  | 5 | 0 |

            [s1]: https://store.steampowered.com/app/222634/
            [s2]: https://steamcommunity.com/sharedfiles/filedetails/?id=3001
            [s3]: https://store.steampowered.com/app/325981/

            """;

        Assert.Equal(expected.ReplaceLineEndings("\n"), text);
    }

    [Fact]
    public void Markdown_WithSummary_StartsWithTheTitleAndCounts()
    {
        var options = new ContentReportOptions { AppVersion = "0.4.1" };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expectedStart = """
            # Settle Carlisle: content report

            - Created: 2026-12-01 14:32
            - Railworks Forge 0.4.1
            - Route scenery and track files read: 120
            - Scenarios read: 2
            - Products: 4 · not installed: 1 · partly installed: 1 · installed: 2
            - Blueprints used: 14

            | Status |
            """;

        Assert.StartsWith(expectedStart.ReplaceLineEndings("\n"), text);
    }

    [Fact]
    public void Markdown_WithMissingBlueprints_ListsThemUnderEachProduct()
    {
        var options = new ContentReportOptions
        {
            IncludeSummary = false,
            Detail = ContentReportDetail.WithMissingBlueprints,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expectedDetails = """
            ## Details

            ### `RSC\SettleCarlisle` · Not installed

            **Missing blueprints (3)**

            - `Scenery\Coach.xml`
            - `Scenery\Signal.xml`
            - `Scenery\Wall.xml`

            ### `AP\Trees` · Partly installed

            **Missing blueprints (1)**

            - `Scenery\Oak.xml`

            """;

        Assert.EndsWith(expectedDetails.ReplaceLineEndings("\n"), text);
        Assert.DoesNotContain("Used by (", text);
    }

    [Fact]
    public void Markdown_WithUsers_ListsWhatUsesEachProduct()
    {
        var options = new ContentReportOptions
        {
            IncludeSummary = false,
            Detail = ContentReportDetail.WithUsers,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expectedUsers = """
            **Used by (2)**

            - Route scenery and track
            - Morning \| Express
            """;

        Assert.Contains(expectedUsers.ReplaceLineEndings("\n"), text);
        Assert.Contains("### `DTG\\Class66` · Installed\n\n**Used by (1)**\n\n- =Night run\n", text);
    }

    [Fact]
    public void Markdown_EscapesPipesAndSharesOneLinkBetweenProductsOfOneAddOn()
    {
        var addOn = ContentOrigin.FromDlc(new SteamAddOn(222634, "Settle | Carlisle"));
        var first = Product("RSC", "Settle|Carlisle", ProductStatus.NotInstalled, addOn, 1, [Blueprint("A.xml")]);
        var second = Product("RSC", "SettleCarlisleAssets", ProductStatus.NotInstalled, addOn, 1, [Blueprint("B.xml")]);
        var report = Report([first, second]) with { RouteName = "Settle | Carlisle" };
        var columns = ContentReportColumns.Product | ContentReportColumns.Source | ContentReportColumns.StorePage;
        var options = new ContentReportOptions { Columns = columns };

        var text = ContentReportWriter.Write(report, options);

        Assert.StartsWith("# Settle \\| Carlisle: content report\n", text);
        Assert.Contains("| `RSC\\Settle\\|Carlisle` | Settle \\| Carlisle | [Steam page][s1] |\n", text);
        Assert.Contains("| `RSC\\SettleCarlisleAssets` | Settle \\| Carlisle | [Steam page][s1] |\n", text);
        Assert.EndsWith("|\n\n[s1]: https://store.steampowered.com/app/222634/\n", text);
    }

    [Fact]
    public void Csv_ProductsOnly_WritesOneRowPerProduct()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.Csv,
            IncludeSummary = false,
            Columns = ContentReportColumns.All,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expected = """
            Status,Product,Source,Store page,Blueprints used,Missing,Used by,Product folder
            Not installed,RSC\SettleCarlisle,Settle to Carlisle,https://store.steampowered.com/app/222634/,3,3,"Route scenery, 1 scenario",Assets\RSC\SettleCarlisle
            Partly installed,AP\Trees,Workshop item,https://steamcommunity.com/sharedfiles/filedetails/?id=3001,4,1,Route scenery,Assets\AP\Trees
            Installed,DTG\Class66,Steam DLC 325981,https://store.steampowered.com/app/325981/,2,0,1 scenario,Assets\DTG\Class66
            Installed,Kuju\RailSimulator,Base game,,5,0,"Route scenery, 1 scenario",Assets\Kuju\RailSimulator

            """;

        Assert.Equal(expected.ReplaceLineEndings("\n"), text);
    }

    [Fact]
    public void Csv_WithMissingBlueprints_WritesARowPerMissingBlueprint()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.Csv,
            IncludeSummary = false,
            Columns = ContentReportColumns.Product,
            Detail = ContentReportDetail.WithMissingBlueprints,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expected = """
            Product,Missing blueprint
            RSC\SettleCarlisle,Scenery\Coach.xml
            RSC\SettleCarlisle,Scenery\Signal.xml
            RSC\SettleCarlisle,Scenery\Wall.xml
            AP\Trees,Scenery\Oak.xml
            DTG\Class66,
            Kuju\RailSimulator,

            """;

        Assert.Equal(expected.ReplaceLineEndings("\n"), text);
    }

    [Fact]
    public void Csv_WithUsers_NamesEveryUserAndNeutralisesFormulas()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.Csv,
            IncludeSummary = false,
            Columns = ContentReportColumns.Product,
            Detail = ContentReportDetail.WithUsers,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var lines = text.Split('\n');

        Assert.Equal("Product,Used by,Missing blueprint", lines[0]);
        Assert.Equal(@"RSC\SettleCarlisle,Route scenery and track; Morning | Express,Scenery\Coach.xml", lines[1]);
        Assert.Equal(@"DTG\Class66,'=Night run,", lines[5]);
    }

    [Fact]
    public void Csv_WithSummary_StartsWithCommentLines()
    {
        var options = new ContentReportOptions { Format = ContentReportFormat.Csv };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var lines = text.Split('\n');

        Assert.Equal("# Settle Carlisle: content report", lines[0]);
        Assert.Equal("# Created: 2026-12-01 14:32", lines[1]);
        Assert.StartsWith("Status,Product,", lines[6]);
    }

    [Fact]
    public void PlainText_ProductsOnly_WritesOneLinePerProductWithStatusInCapitals()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.PlainText,
            IncludeSummary = false,
            Columns = ContentReportColumns.Status | ContentReportColumns.Product,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expected = """
            Status            Product
            ----------------  ------------------
            NOT INSTALLED     RSC\SettleCarlisle
            PARTLY INSTALLED  AP\Trees
            INSTALLED         DTG\Class66
            INSTALLED         Kuju\RailSimulator

            """;

        Assert.Equal(expected.ReplaceLineEndings("\n"), text);
    }

    [Fact]
    public void PlainText_WithMissingBlueprints_IndentsThemUnderTheProduct()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.PlainText,
            IncludeSummary = false,
            Columns = ContentReportColumns.Status | ContentReportColumns.Product,
            Detail = ContentReportDetail.WithMissingBlueprints,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expectedBlock = """
            NOT INSTALLED     RSC\SettleCarlisle
                Missing blueprints (3)
                    Scenery\Coach.xml
                    Scenery\Signal.xml
                    Scenery\Wall.xml

            PARTLY INSTALLED  AP\Trees
                Missing blueprints (1)
                    Scenery\Oak.xml

            INSTALLED         DTG\Class66
            INSTALLED         Kuju\RailSimulator

            """;

        Assert.EndsWith(expectedBlock.ReplaceLineEndings("\n"), text);
    }

    [Fact]
    public void PlainText_WithUsers_IndentsUsersUnderTheProduct()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.PlainText,
            IncludeSummary = false,
            Columns = ContentReportColumns.Product,
            Detail = ContentReportDetail.WithUsers,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expectedBlock = """
            Kuju\RailSimulator
                Used by (2)
                    Route scenery and track
                    Morning | Express


            """;

        Assert.EndsWith(expectedBlock.ReplaceLineEndings("\n"), text);
    }

    [Fact]
    public void Json_ProductsOnly_UsesStableKeysAndSchemaVersion()
    {
        var options = new ContentReportOptions { Format = ContentReportFormat.Json, AppVersion = "0.4.1" };

        var text = ContentReportWriter.Write(RouteReport(), options);

        using var document = JsonDocument.Parse(text);
        var root = document.RootElement;
        var rootKeys = PropertyNames(root);
        var first = root.GetProperty("products")[0];
        var source = first.GetProperty("source");

        Assert.Equal(
            [
                "schemaVersion",
                "subject",
                "route",
                "scenario",
                "createdAt",
                "appVersion",
                "summary",
                "products",
                "errors",
                "unreadableRouteFiles",
            ],
            rootKeys);
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("route", root.GetProperty("subject").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("scenario").ValueKind);
        Assert.Equal("2026-12-01T14:32:00+00:00", root.GetProperty("createdAt").GetString());
        Assert.Equal(1, root.GetProperty("summary").GetProperty("notInstalled").GetInt32());
        Assert.Equal(
            ["provider", "product", "status", "source", "isBaseGame", "blueprintCount", "missingCount"],
            PropertyNames(first));
        Assert.Equal("notInstalled", first.GetProperty("status").GetString());
        Assert.Equal(["kind", "title", "steamAppId", "workshopId", "url"], PropertyNames(source));
        Assert.Equal("dlc", source.GetProperty("kind").GetString());
        Assert.Equal(222634, source.GetProperty("steamAppId").GetInt32());
        Assert.Equal(JsonValueKind.Null, source.GetProperty("workshopId").ValueKind);
    }

    [Fact]
    public void Json_SourceKinds_NameWorkshopAndBaseGame()
    {
        var options = new ContentReportOptions { Format = ContentReportFormat.Json };

        var text = ContentReportWriter.Write(RouteReport(), options);

        using var document = JsonDocument.Parse(text);
        var products = document.RootElement.GetProperty("products");
        var workshop = products[1].GetProperty("source");
        var baseGame = products[3];

        Assert.Equal("workshop", workshop.GetProperty("kind").GetString());
        Assert.Equal(3001UL, workshop.GetProperty("workshopId").GetUInt64());
        Assert.Equal("baseGame", baseGame.GetProperty("source").GetProperty("kind").GetString());
        Assert.True(baseGame.GetProperty("isBaseGame").GetBoolean());
    }

    [Fact]
    public void Json_WithMissingBlueprints_AddsTheirIds()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.Json,
            Detail = ContentReportDetail.WithMissingBlueprints,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        using var document = JsonDocument.Parse(text);
        var first = document.RootElement.GetProperty("products")[0];
        var missing = first.GetProperty("missingBlueprints");

        Assert.Equal(3, missing.GetArrayLength());
        Assert.Equal(@"Scenery\Coach.xml", missing[0].GetString());
        Assert.False(first.TryGetProperty("usedBy", out _));
    }

    [Fact]
    public void Json_WithUsers_AddsUsersWithKinds()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.Json,
            Detail = ContentReportDetail.WithUsers,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        using var document = JsonDocument.Parse(text);
        var usedBy = document.RootElement.GetProperty("products")[0].GetProperty("usedBy");

        Assert.Equal(2, usedBy.GetArrayLength());
        Assert.Equal("routeScenery", usedBy[0].GetProperty("kind").GetString());
        Assert.Equal("scenario", usedBy[1].GetProperty("kind").GetString());
        Assert.Equal("scenario-1", usedBy[1].GetProperty("id").GetString());
        Assert.Equal("Morning | Express", usedBy[1].GetProperty("name").GetString());
    }

    [Fact]
    public void Json_WithoutSummary_LeavesOutTheSummaryObject()
    {
        var options = new ContentReportOptions { Format = ContentReportFormat.Json, IncludeSummary = false };

        var text = ContentReportWriter.Write(RouteReport(), options);

        using var document = JsonDocument.Parse(text);

        Assert.False(document.RootElement.TryGetProperty("summary", out _));
    }

    [Fact]
    public void OnlyMissing_ListsProductsThatAreNotFullyInstalledButKeepsTheCounts()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.PlainText,
            ProductFilter = ContentProductFilter.OnlyMissing,
            Columns = ContentReportColumns.Product,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        Assert.Contains("Products: 4 · not installed: 1 · partly installed: 1 · installed: 2\n", text);
        Assert.Contains("Products in this report: 2\n", text);
        Assert.Contains("RSC\\SettleCarlisle\nAP\\Trees\n", text);
        Assert.DoesNotContain("Class66", text);
        Assert.DoesNotContain("RailSimulator", text);
    }

    [Fact]
    public void LeaveOutBaseGame_DropsBaseGameProductsFromTheListAndCounts()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.PlainText,
            LeaveOutBaseGame = true,
            Columns = ContentReportColumns.Product,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        Assert.Contains("Products: 3 · not installed: 1 · partly installed: 1 · installed: 1\n", text);
        Assert.Contains("Blueprints used: 9\n", text);
        Assert.DoesNotContain("Products in this report", text);
        Assert.DoesNotContain("RailSimulator", text);
    }

    [Fact]
    public void WithoutRouteScenery_RecountsFromWhatTheScenariosUse()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.Csv,
            IncludeRouteScenery = false,
            Columns = CountColumns,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expected = """
            # Settle Carlisle: content report
            # Created: 2026-12-01 14:32
            # Scenarios read: 2
            # Products: 3 · not installed: 1 · partly installed: 0 · installed: 2
            # Blueprints used: 5
            Status,Product,Blueprints used,Missing,Used by
            Not installed,RSC\SettleCarlisle,1,1,1 scenario
            Installed,DTG\Class66,2,0,1 scenario
            Installed,Kuju\RailSimulator,2,0,1 scenario

            """;

        Assert.Equal(expected.ReplaceLineEndings("\n"), text);
    }

    [Fact]
    public void WithoutScenarios_RecountsFromWhatTheRouteSceneryUses()
    {
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.Csv,
            IncludeScenarios = false,
            Columns = CountColumns,
        };

        var text = ContentReportWriter.Write(RouteReport(), options);

        var expected = """
            # Settle Carlisle: content report
            # Created: 2026-12-01 14:32
            # Route scenery and track files read: 120
            # Products: 3 · not installed: 1 · partly installed: 1 · installed: 1
            # Blueprints used: 9
            Status,Product,Blueprints used,Missing,Used by
            Not installed,RSC\SettleCarlisle,2,2,Route scenery
            Partly installed,AP\Trees,4,1,Route scenery
            Installed,Kuju\RailSimulator,3,0,Route scenery

            """;

        Assert.Equal(expected.ReplaceLineEndings("\n"), text);
    }

    [Fact]
    public void GetCounts_FollowsTheUserAndBaseGameFilters()
    {
        var options = new ContentReportOptions
        {
            IncludeScenarios = false,
            LeaveOutBaseGame = true,
            ProductFilter = ContentProductFilter.OnlyMissing,
        };

        var counts = ContentReportWriter.GetCounts(RouteReport(), options);

        Assert.Equal(2, counts.Products);
        Assert.Equal(1, counts.NotInstalled);
        Assert.Equal(1, counts.PartlyInstalled);
        Assert.Equal(0, counts.Installed);
        Assert.Equal(6, counts.Blueprints);
        Assert.Equal(2, counts.Listed);
    }

    [Fact]
    public void ScenarioReport_NamesTheScenarioAndRoute()
    {
        var report = RouteReport() with
        {
            Subject = ContentReportSubject.Scenario,
            ScenarioName = "Morning | Express",
            RouteFilesRead = 0,
            ScenariosRead = 1,
        };
        var options = new ContentReportOptions
        {
            Format = ContentReportFormat.PlainText,
            Columns = ContentReportColumns.Product | ContentReportColumns.UsedBy,
            IncludeScenarios = false,
        };

        var text = ContentReportWriter.Write(report, options);

        var lines = text.Split('\n');

        Assert.Equal("Morning | Express (Settle Carlisle): content report", lines[0]);
        Assert.Equal("Read: the scenario’s services, consists and the objects it places", lines[2]);
        Assert.Contains("RSC\\SettleCarlisle  Route scenery, This scenario\n", text);
    }

    [Fact]
    public void ScenarioReport_Json_NamesTheScenario()
    {
        var report = RouteReport() with
        {
            Subject = ContentReportSubject.Scenario,
            ScenarioName = "Morning | Express",
        };
        var options = new ContentReportOptions { Format = ContentReportFormat.Json };

        var text = ContentReportWriter.Write(report, options);

        using var document = JsonDocument.Parse(text);

        Assert.Equal("scenario", document.RootElement.GetProperty("subject").GetString());
        Assert.Equal("Morning | Express", document.RootElement.GetProperty("scenario").GetString());
    }

    [Fact]
    public void Errors_AreCountedAndListedWhenScenariosAreIncluded()
    {
        var report = RouteReport() with
        {
            Errors = [new ContentReportError("scenario-3", "Broken", "The file is damaged")],
        };
        var options = new ContentReportOptions { Columns = ContentReportColumns.Product };

        var text = ContentReportWriter.Write(report, options);
        var withoutScenarios = ContentReportWriter.Write(report, options with { IncludeScenarios = false });

        Assert.Contains("- Scenarios that could not be read: 1\n", text);
        Assert.EndsWith("## Scenarios and files that could not be read\n\n- Broken: The file is damaged\n", text);
        Assert.DoesNotContain("Broken", withoutScenarios);
    }

    [Fact]
    public void Csv_WithSummary_KeepsEachSummaryLineInOneCell()
    {
        var report = RouteReport() with { RouteName = "Settle, \"Carlisle\"" };
        var options = new ContentReportOptions { Format = ContentReportFormat.Csv };

        var text = ContentReportWriter.Write(report, options);

        Assert.StartsWith("\"# Settle, \"\"Carlisle\"\": content report\"\n", text);
    }

    [Fact]
    public void Markdown_EscapesFormattingInNamesOutsideTheTable()
    {
        var scenario = new ContentUser(ContentUserKind.Scenario, "scenario-9", "[s1] *Night* <run>");
        var product = Product("DTG", "Class66", ProductStatus.Installed, ContentOrigin.None, 1, []) with
        {
            UsedBy = [scenario],
            UsageByKind = [new ContentKindUsage(ContentUserKind.Scenario, 1, [])],
        };
        var report = Report([product]) with { RouteName = "_Settle_ #1" };
        var options = new ContentReportOptions
        {
            Detail = ContentReportDetail.WithUsers,
            Columns = ContentReportColumns.Product | ContentReportColumns.UsedBy,
        };

        var text = ContentReportWriter.Write(report, options);

        Assert.StartsWith("# \\_Settle\\_ \\#1: content report\n", text);
        Assert.Contains("- \\[s1\\] \\*Night\\* \\<run\\>\n", text);
    }

    [Fact]
    public void UnreadableRouteFiles_AreListedOnlyWithRouteScenery()
    {
        var report = RouteReport() with
        {
            UnreadableRouteFiles = [new ContentReportFileError(@"\Content\Routes\r\Scenery\a.bin", "Damaged")],
        };
        var options = new ContentReportOptions { Columns = ContentReportColumns.Product };
        var json = options with { Format = ContentReportFormat.Json };

        var text = ContentReportWriter.Write(report, options);
        var withoutRouteScenery = ContentReportWriter.Write(report, options with { IncludeRouteScenery = false });
        using var document = JsonDocument.Parse(ContentReportWriter.Write(report, json));
        var file = document.RootElement.GetProperty("unreadableRouteFiles")[0];

        Assert.Contains("- Route files that could not be read: 1\n", text);
        Assert.EndsWith("- \\\\Content\\\\Routes\\\\r\\\\Scenery\\\\a.bin: Damaged\n", text);
        Assert.DoesNotContain("a.bin", withoutRouteScenery);
        Assert.Equal(@"\Content\Routes\r\Scenery\a.bin", file.GetProperty("path").GetString());
    }

    [Fact]
    public void GetFileExtension_MatchesTheFormat()
    {
        Assert.Equal("md", ContentReportWriter.GetFileExtension(ContentReportFormat.Markdown));
        Assert.Equal("csv", ContentReportWriter.GetFileExtension(ContentReportFormat.Csv));
        Assert.Equal("json", ContentReportWriter.GetFileExtension(ContentReportFormat.Json));
        Assert.Equal("txt", ContentReportWriter.GetFileExtension(ContentReportFormat.PlainText));
    }

    private static List<string> PropertyNames(JsonElement element)
    {
        var names = new List<string>();

        foreach (var property in element.EnumerateObject())
        {
            names.Add(property.Name);
        }

        return names;
    }

    // Route scenery and two scenarios, with one product of each status, a base game product, and a product that only a
    // scenario uses. The route scenery and the scenarios miss different blueprints of RSC\SettleCarlisle.
    private static ContentReport RouteReport()
    {
        var coach = Blueprint(@"Scenery\Coach.xml");
        var signal = Blueprint(@"Scenery\Signal.xml");
        var wall = Blueprint(@"Scenery\Wall.xml");
        var oak = Blueprint(@"Scenery\Oak.xml");
        var settleToCarlisle = ContentOrigin.FromDlc(new SteamAddOn(222634, "Settle to Carlisle"));
        var untitledDlc = ContentOrigin.FromDlc(new SteamAddOn(325981, null));

        var settleCarlisleRead = Product(
            "RSC",
            "SettleCarlisle",
            ProductStatus.NotInstalled,
            settleToCarlisle,
            3,
            [coach, signal, wall]);
        var settleCarlisle = settleCarlisleRead with
        {
            UsedBy = [RouteScenery, MorningExpress],
            UsageByKind =
            [
                new ContentKindUsage(ContentUserKind.RouteScenery, 2, [signal, wall]),
                new ContentKindUsage(ContentUserKind.Scenario, 1, [coach]),
            ],
        };

        var workshopItem = ContentOrigin.FromWorkshop(3001);
        var treesRead = Product("AP", "Trees", ProductStatus.PartlyInstalled, workshopItem, 4, [oak]);
        var trees = treesRead with
        {
            UsedBy = [RouteScenery],
            UsageByKind = [new ContentKindUsage(ContentUserKind.RouteScenery, 4, [oak])],
        };

        var class66Read = Product("DTG", "Class66", ProductStatus.Installed, untitledDlc, 2, []);
        var class66 = class66Read with
        {
            UsedBy = [NightRun],
            UsageByKind = [new ContentKindUsage(ContentUserKind.Scenario, 2, [])],
        };

        var railSimulatorRead = Product("Kuju", "RailSimulator", ProductStatus.Installed, ContentOrigin.None, 5, []);
        var railSimulator = railSimulatorRead with
        {
            IsBaseGame = true,
            UsedBy = [RouteScenery, MorningExpress],
            UsageByKind =
            [
                new ContentKindUsage(ContentUserKind.RouteScenery, 3, []),
                new ContentKindUsage(ContentUserKind.Scenario, 2, []),
            ],
        };

        var report = Report([settleCarlisle, trees, class66, railSimulator]);

        return report with
        {
            RouteFilesRead = 120,
            ScenariosRead = 2,
        };
    }

    private static ContentReport Report(List<ContentReportProduct> products)
    {
        var blueprintCount = 0;

        foreach (var product in products)
        {
            blueprintCount += product.BlueprintCount;
        }

        return new ContentReport
        {
            Subject = ContentReportSubject.Route,
            RouteName = "Settle Carlisle",
            CreatedAt = new DateTimeOffset(2026, 12, 1, 14, 32, 0, TimeSpan.Zero),
            Duration = TimeSpan.FromSeconds(12),
            RouteFilesRead = 0,
            ScenariosRead = 0,
            BlueprintCount = blueprintCount,
            Products = products,
        };
    }

    private static ContentReportProduct Product(
        string provider,
        string product,
        ProductStatus status,
        ContentOrigin origin,
        int blueprintCount,
        List<Blueprint> missing)
    {
        return new ContentReportProduct
        {
            Product = new ProductId { Provider = provider, Product = product },
            Status = status,
            Origin = origin,
            IsBaseGame = false,
            BlueprintCount = blueprintCount,
            MissingBlueprints = missing,
            UsedBy = [],
        };
    }

    private static Blueprint Blueprint(string blueprintId)
    {
        return new Blueprint
        {
            BlueprintSetIdProvider = "Test",
            BlueprintSetIdProduct = "Test",
            BlueprintId = blueprintId,
        };
    }
}
