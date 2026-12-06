using System.Globalization;

using Echoes;

using NSubstitute;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;
using RailworksForge.Core.ContentReports;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Reports;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public sealed class ExportContentReportViewModelTests : IDisposable
{
    private readonly CultureInfo _previousCulture = TranslationProvider.Culture;
    private readonly Route _route = TestData.Route("ECML/North");
    private readonly Scenario _scenario;
    private readonly IContentReportService _reports = Substitute.For<IContentReportService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly IStoragePickerService _picker = Substitute.For<IStoragePickerService>();

    private readonly ContentUser _routeScenery;
    private readonly ContentUser _morningRun = new(ContentUserKind.Scenario, "scenario-1", "Morning run");

    public ExportContentReportViewModelTests()
    {
        TranslationProvider.SetCulture(CultureInfo.GetCultureInfo("en-GB"));

        _scenario = TestData.Scenario("Morning run") with { Route = _route };
        _routeScenery = new ContentUser(ContentUserKind.RouteScenery, _route.Id, _route.Name);
    }

    public void Dispose()
    {
        TranslationProvider.SetCulture(_previousCulture);
    }

    [Fact]
    public async Task Activate_ReadsTheRouteOnceAndShowsCountsAndScopeTexts()
    {
        var dialog = CreateRouteDialog(RouteReport());

        await dialog.Activate();

        await _reports.Received(1).BuildForRoute(
            _route,
            true,
            true,
            AnyProgress(),
            Arg.Any<CancellationToken>());
        Assert.True(dialog.ShowsOptions);
        Assert.True(dialog.CanExport);
        Assert.Equal(4, dialog.ProductCount);
        Assert.Equal(2, dialog.InstalledCount);
        Assert.Equal(1, dialog.PartlyInstalledCount);
        Assert.Equal(1, dialog.NotInstalledCount);
        Assert.Equal("All products · 4", dialog.AllProductsText);
        Assert.Equal("Only products with missing content · 2", dialog.OnlyMissingProductsText);
        Assert.Equal("Route scenery and track · 120 files", dialog.RouteSceneryText);
        Assert.Equal("Scenarios · 2", dialog.ScenariosText);
        Assert.StartsWith("# ECML/North: content report", dialog.Preview);
        Assert.StartsWith("Markdown · ", dialog.PreviewInfo);
    }

    [Fact]
    public async Task Activate_CountsUnreadableScenariosBesideTheScenariosRead()
    {
        var unreadable = new ContentReportError("scenario-9", "Broken run", "Could not parse");
        var report = RouteReport() with { Errors = [unreadable] };
        var dialog = CreateRouteDialog(report);

        await dialog.Activate();

        Assert.Equal("Scenarios · 2 (1 unreadable)", dialog.ScenariosText);
    }

    [Fact]
    public async Task ChangingOptions_RebuildsThePreviewWithoutReadingAgain()
    {
        var dialog = CreateRouteDialog(RouteReport());
        await dialog.Activate();

        dialog.SetFormatCommand.Execute(ContentReportFormat.Json);
        dialog.SetProductFilterCommand.Execute(ContentProductFilter.OnlyMissing);
        dialog.LeaveOutBaseGame = true;
        dialog.SetDetailCommand.Execute(ContentReportDetail.WithUsers);
        dialog.IncludeSummary = false;

        Assert.True(dialog.IsJson);
        Assert.False(dialog.CanChooseColumns);
        Assert.Contains("\"schemaVersion\": 1", dialog.Preview);
        Assert.Contains("\"usedBy\"", dialog.Preview);
        Assert.DoesNotContain("\"summary\"", dialog.Preview);
        Assert.DoesNotContain("RailSimulator", dialog.Preview);
        Assert.Equal(3, dialog.ProductCount);
        Assert.StartsWith("JSON · ", dialog.PreviewInfo);
        await _reports.Received(1).BuildForRoute(
            Arg.Any<Route>(),
            Arg.Any<bool>(),
            Arg.Any<bool>(),
            AnyProgress(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IncludeToggles_NarrowTheReportWithoutReadingAgain()
    {
        var dialog = CreateRouteDialog(RouteReport());
        await dialog.Activate();

        dialog.IncludeScenarios = false;

        Assert.Equal(3, dialog.ProductCount);
        Assert.DoesNotContain("Class66", dialog.Preview);

        dialog.IncludeRouteScenery = false;

        Assert.False(dialog.HasUsers);
        Assert.False(dialog.CanExport);
        Assert.False(dialog.CopyToClipboardCommand.CanExecute(null));

        dialog.IncludeScenarios = true;

        Assert.Equal(2, dialog.ProductCount);
        Assert.Contains("Class66", dialog.Preview);
        Assert.True(dialog.CanExport);
        await _reports.Received(1).BuildForRoute(
            Arg.Any<Route>(),
            Arg.Any<bool>(),
            Arg.Any<bool>(),
            AnyProgress(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NoColumns_DisablesCopyAndSaveOutsideJson()
    {
        var dialog = CreateRouteDialog(RouteReport());
        await dialog.Activate();

        dialog.IncludeStatusColumn = false;
        dialog.IncludeProductColumn = false;
        dialog.IncludeSourceColumn = false;
        dialog.IncludeStorePageColumn = false;
        dialog.IncludeBlueprintsUsedColumn = false;
        dialog.IncludeMissingColumn = false;

        Assert.False(dialog.SaveCommand.CanExecute(null));

        dialog.SetFormatCommand.Execute(ContentReportFormat.Json);

        Assert.True(dialog.SaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task ScenarioReport_ReadsTheScenarioThenTheRouteSceneryOnlyOnTheFirstTick()
    {
        var withoutRouteScenery = ScenarioReport(includesRouteScenery: false);
        var withRouteScenery = ScenarioReport(includesRouteScenery: true);
        _reports
            .BuildForScenario(_scenario, false, AnyProgress(), Arg.Any<CancellationToken>())
            .Returns(withoutRouteScenery);
        _reports
            .BuildForScenario(_scenario, true, AnyProgress(), Arg.Any<CancellationToken>())
            .Returns(withRouteScenery);
        var dialog = CreateScenarioDialog();

        await dialog.Activate();

        Assert.True(dialog.IsScenarioReport);
        Assert.False(dialog.IncludeRouteScenery);
        Assert.Equal("The route’s own scenery and track", dialog.RouteSceneryText);
        Assert.Equal(1, dialog.ProductCount);
        Assert.StartsWith("# Morning run (ECML/North): content report", dialog.Preview);

        dialog.IncludeRouteScenery = true;

        await Wait.Until(() => dialog.ProductCount == 2, "the route scenery to be read");

        Assert.Equal("The route’s own scenery and track · 120 files", dialog.RouteSceneryText);

        dialog.IncludeRouteScenery = false;

        Assert.Equal(1, dialog.ProductCount);

        dialog.IncludeRouteScenery = true;

        Assert.Equal(2, dialog.ProductCount);
        await _reports.Received(1).BuildForScenario(
            _scenario,
            false,
            AnyProgress(),
            Arg.Any<CancellationToken>());
        await _reports.Received(1).BuildForScenario(
            _scenario,
            true,
            AnyProgress(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Progress_MarksEachStepAndDescribesTheCurrentScenario()
    {
        var release = new TaskCompletionSource<ContentReport>(TaskCreationOptions.RunContinuationsAsynchronously);
        _reports
            .BuildForRoute(_route, true, true, AnyProgress(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var progress = call.Arg<IProgress<ContentReportProgress>>();
                var update = new ContentReportProgress
                {
                    Stage = ContentReportStage.ReadingScenarios,
                    Completed = 3,
                    Total = 12,
                    CurrentName = "Morning run",
                };

                progress.Report(update);

                return release.Task;
            });
        var dialog = new ExportContentReportViewModel(RouteTarget(), _reports, _clipboard, _picker);

        var activation = dialog.Activate();

        await Wait.Until(() => dialog.Steps[1].IsActive, "the scenarios step to start");

        Assert.Equal(3, dialog.Steps.Count);
        Assert.True(dialog.Steps[0].IsDone);
        Assert.True(dialog.Steps[2].IsPending);
        Assert.Equal("3 of 12 · Morning run", dialog.Steps[1].Detail);
        Assert.Equal(25, dialog.ReadingProgress);
        Assert.True(dialog.IsLoading);
        Assert.False(dialog.ShowsOptions);
        Assert.False(dialog.CanExport);

        release.SetResult(RouteReport());
        await activation;

        Assert.All(dialog.Steps, step => Assert.True(step.IsDone));
        Assert.True(dialog.ShowsOptions);
    }

    [Fact]
    public async Task CancelReading_StopsTheReadAndClosesTheDialog()
    {
        var entered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<ContentReport>(TaskCreationOptions.RunContinuationsAsynchronously);
        _reports
            .BuildForRoute(_route, true, true, AnyProgress(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                entered.SetResult(call.Arg<CancellationToken>());

                return release.Task;
            });
        var dialog = new ExportContentReportViewModel(RouteTarget(), _reports, _clipboard, _picker);
        var closed = false;
        dialog.CloseRequested += _ => closed = true;

        var activation = dialog.Activate();
        var token = await entered.Task;

        dialog.CancelReadingCommand.Execute(null);
        release.SetCanceled(token);
        await activation;

        Assert.True(token.IsCancellationRequested);
        Assert.True(closed);
        Assert.False(dialog.HasReport);
    }

    [Fact]
    public async Task CancelReadingTheRouteScenery_KeepsTheScenarioReportAndUnticks()
    {
        var entered = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<ContentReport>(TaskCreationOptions.RunContinuationsAsynchronously);
        _reports
            .BuildForScenario(_scenario, false, AnyProgress(), Arg.Any<CancellationToken>())
            .Returns(ScenarioReport(includesRouteScenery: false));
        _reports
            .BuildForScenario(_scenario, true, AnyProgress(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                entered.SetResult(call.Arg<CancellationToken>());

                return release.Task;
            });
        var dialog = CreateScenarioDialog();
        var closed = false;
        dialog.CloseRequested += _ => closed = true;
        await dialog.Activate();

        dialog.IncludeRouteScenery = true;
        var token = await entered.Task;
        dialog.CancelReadingCommand.Execute(null);
        release.SetCanceled(token);

        await Wait.Until(() => !dialog.IncludeRouteScenery, "the route scenery to be unticked");

        Assert.False(closed);
        Assert.True(dialog.ShowsOptions);
        Assert.Equal(1, dialog.ProductCount);
    }

    [Fact]
    public async Task SwitchingToCsv_LeavesOutTheSummaryAndOtherFormatsBringItBack()
    {
        var dialog = CreateRouteDialog(RouteReport());
        await dialog.Activate();

        dialog.SetFormatCommand.Execute(ContentReportFormat.Csv);

        Assert.False(dialog.IncludeSummary);
        Assert.StartsWith("Status,Product,", dialog.Preview);

        dialog.SetFormatCommand.Execute(ContentReportFormat.Markdown);

        Assert.True(dialog.IncludeSummary);
    }

    [Fact]
    public async Task FailedRouteSceneryRead_HidesTheOptionsBehindTheErrorUntilDismissed()
    {
        _reports
            .BuildForScenario(_scenario, false, AnyProgress(), Arg.Any<CancellationToken>())
            .Returns(ScenarioReport(includesRouteScenery: false));
        _reports
            .BuildForScenario(_scenario, true, AnyProgress(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<ContentReport>(new IOException("The route could not be read")));
        var dialog = CreateScenarioDialog();
        await dialog.Activate();

        dialog.IncludeRouteScenery = true;

        await Wait.Until(() => dialog.Loading.HasError, "the route scenery read to fail");
        await Wait.Until(() => !dialog.IncludeRouteScenery, "the route scenery to be unticked");

        Assert.False(dialog.ShowsOptions);

        dialog.Loading.DismissCommand.Execute(null);

        Assert.True(dialog.ShowsOptions);
        Assert.Equal(1, dialog.ProductCount);
    }

    [Fact]
    public async Task Retry_AfterAFailedRead_ShowsTheNewReadsProgress()
    {
        var attempts = 0;
        IProgress<ContentReportProgress>? retryProgress = null;
        var release = new TaskCompletionSource<ContentReport>(TaskCreationOptions.RunContinuationsAsynchronously);
        _reports
            .BuildForRoute(_route, true, true, AnyProgress(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var progress = call.Arg<IProgress<ContentReportProgress>>();
                var isFirstAttempt = ++attempts is 1;

                if (isFirstAttempt)
                {
                    progress.Report(FileProgress(900));

                    return Task.FromException<ContentReport>(new IOException("A file is locked"));
                }

                retryProgress = progress;
                progress.Report(FileProgress(0));

                return release.Task;
            });
        var dialog = new ExportContentReportViewModel(RouteTarget(), _reports, _clipboard, _picker);
        await dialog.Activate();
        await Wait.Until(() => dialog.Loading.HasError, "the first read to fail");

        var retry = dialog.Loading.RetryCommand.ExecuteAsync(null);

        await Wait.Until(() => dialog.Steps[0].Detail == "0 of 1000 files", "the retry to start");

        retryProgress!.Report(FileProgress(100));

        await Wait.Until(() => dialog.ReadingProgress == 10, "the retry's progress to show");

        Assert.Equal("100 of 1000 files", dialog.Steps[0].Detail);

        release.SetResult(RouteReport());
        await retry;
    }

    [Fact]
    public async Task CopyToClipboard_CopiesTheWholeReportAndCloses()
    {
        var dialog = CreateRouteDialog(RouteReport());
        await dialog.Activate();
        object? closedWith = null;
        dialog.CloseRequested += result => closedWith = result;

        await dialog.CopyToClipboardCommand.ExecuteAsync(null);

        await _clipboard.Received(1).SetText(Arg.Is<string>(text => text.StartsWith(dialog.Preview)));
        Assert.Equal(Strings.asset_check_report_copied.CurrentValue, closedWith);
    }

    [Fact]
    public async Task Save_WritesTheReportToThePickedFile()
    {
        const string path = "/reports/ECML_North content report.csv";
        var dialog = CreateRouteDialog(RouteReport());
        await dialog.Activate();
        dialog.SetFormatCommand.Execute(ContentReportFormat.Csv);
        TextFileSave? saved = null;
        _picker.SaveTextFile(Arg.Do<TextFileSave>(file => saved = file)).Returns(path);
        object? closedWith = null;
        dialog.CloseRequested += result => closedWith = result;

        await dialog.SaveCommand.ExecuteAsync(null);

        Assert.NotNull(saved);
        Assert.Equal("ECML_North content report.csv", saved.SuggestedFileName);
        Assert.StartsWith(dialog.Preview, saved.Contents);
        Assert.True(saved.IncludeByteOrderMark);
        Assert.Equal(string.Format(Strings.export_saved.CurrentValue, path), closedWith);
    }

    [Fact]
    public async Task Save_WhenWritingFails_ShowsTheErrorAndStaysOpen()
    {
        var dialog = CreateRouteDialog(RouteReport());
        await dialog.Activate();
        _picker
            .SaveTextFile(Arg.Any<TextFileSave>())
            .Returns(Task.FromException<string?>(new UnauthorizedAccessException("Access denied")));
        var closed = false;
        dialog.CloseRequested += _ => closed = true;

        await dialog.SaveCommand.ExecuteAsync(null);

        Assert.Contains("Access denied", dialog.ErrorMessage);
        Assert.False(closed);
    }

    private ExportContentReportViewModel CreateRouteDialog(ContentReport report)
    {
        _reports
            .BuildForRoute(_route, true, true, AnyProgress(), Arg.Any<CancellationToken>())
            .Returns(report);

        return new ExportContentReportViewModel(RouteTarget(), _reports, _clipboard, _picker);
    }

    private static ContentReportProgress FileProgress(int completed)
    {
        return new ContentReportProgress
        {
            Stage = ContentReportStage.ReadingRouteFiles,
            Completed = completed,
            Total = 1000,
        };
    }

    private ExportContentReportViewModel CreateScenarioDialog()
    {
        var target = new ContentReportTarget(_route, _scenario);

        return new ExportContentReportViewModel(target, _reports, _clipboard, _picker);
    }

    private ContentReportTarget RouteTarget()
    {
        return new ContentReportTarget(_route, null);
    }

    private ContentReport RouteReport()
    {
        var nightRun = new ContentUser(ContentUserKind.Scenario, "scenario-2", "Night run");
        var gantry = Blueprint("RSC", "ECMLNorth", @"Scenery\Gantry.xml");
        var oak = Blueprint("AP", "Trees", @"Scenery\Oak.xml");

        ContentReportProduct[] products =
        [
            Product("RSC", "ECMLNorth", ProductStatus.NotInstalled, [gantry], [_routeScenery])
                with { UsageByKind = [new ContentKindUsage(ContentUserKind.RouteScenery, 1, [gantry])] },
            Product("AP", "Trees", ProductStatus.PartlyInstalled, [oak], [_routeScenery, _morningRun]) with
            {
                BlueprintCount = 4,
                UsageByKind =
                [
                    new ContentKindUsage(ContentUserKind.RouteScenery, 3, [oak]),
                    new ContentKindUsage(ContentUserKind.Scenario, 1, []),
                ],
            },
            Product("DTG", "Class66", ProductStatus.Installed, [], [nightRun])
                with { UsageByKind = [new ContentKindUsage(ContentUserKind.Scenario, 1, [])] },
            Product("Kuju", "RailSimulator", ProductStatus.Installed, [], [_routeScenery]) with
            {
                IsBaseGame = true,
                UsageByKind = [new ContentKindUsage(ContentUserKind.RouteScenery, 1, [])],
            },
        ];

        return Report(ContentReportSubject.Route, products) with { ScenariosRead = 2 };
    }

    private ContentReport ScenarioReport(bool includesRouteScenery)
    {
        var gantry = Blueprint("RSC", "ECMLNorth", @"Scenery\Gantry.xml");
        var class66 = Product("DTG", "Class66", ProductStatus.Installed, [], [_morningRun])
            with { UsageByKind = [new ContentKindUsage(ContentUserKind.Scenario, 1, [])] };
        var routeProduct = Product("RSC", "ECMLNorth", ProductStatus.NotInstalled, [gantry], [_routeScenery])
            with { UsageByKind = [new ContentKindUsage(ContentUserKind.RouteScenery, 1, [gantry])] };
        ContentReportProduct[] products = includesRouteScenery ? [routeProduct, class66] : [class66];
        var report = Report(ContentReportSubject.Scenario, products);

        return report with
        {
            ScenarioName = _scenario.Name,
            ScenariosRead = 1,
            RouteFilesRead = includesRouteScenery ? 120 : 0,
        };
    }

    private ContentReport Report(ContentReportSubject subject, ContentReportProduct[] products)
    {
        return new ContentReport
        {
            Subject = subject,
            RouteName = _route.Name,
            CreatedAt = new DateTimeOffset(2026, 12, 1, 14, 32, 0, TimeSpan.Zero),
            Duration = TimeSpan.FromSeconds(3),
            RouteFilesRead = 120,
            ScenariosRead = 0,
            BlueprintCount = 6,
            Products = products,
        };
    }

    private static ContentReportProduct Product(
        string provider,
        string product,
        ProductStatus status,
        Blueprint[] missing,
        ContentUser[] usedBy)
    {
        return new ContentReportProduct
        {
            Product = new ProductId { Provider = provider, Product = product },
            Status = status,
            Origin = ContentOrigin.None,
            IsBaseGame = false,
            BlueprintCount = 1,
            MissingBlueprints = missing,
            UsedBy = usedBy,
        };
    }

    private static IProgress<ContentReportProgress> AnyProgress()
    {
        return Arg.Any<IProgress<ContentReportProgress>>();
    }

    private static Blueprint Blueprint(string provider, string product, string blueprintId)
    {
        return new Blueprint
        {
            BlueprintSetIdProvider = provider,
            BlueprintSetIdProduct = product,
            BlueprintId = blueprintId,
        };
    }
}
