using RailworksForge.Core.Assets;
using RailworksForge.Core.Scenarios;
using RailworksForge.Tests.Support;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

public class ItemViewModelTests
{
    [Theory]
    [InlineData(AcquisitionState.Missing, false, RowHighlightState.Missing)]
    [InlineData(AcquisitionState.Partial, false, RowHighlightState.Partial)]
    [InlineData(AcquisitionState.Missing, true, RowHighlightState.Missing)]
    [InlineData(AcquisitionState.Found, true, RowHighlightState.Player)]
    [InlineData(AcquisitionState.Found, false, RowHighlightState.None)]
    [InlineData(AcquisitionState.Unknown, false, RowHighlightState.None)]
    public void Consist_HighlightsMissingStockBeforeThePlayer(AcquisitionState state, bool isPlayer, RowHighlightState expected)
    {
        var consist = TestData.Consist(state: state, isPlayer: isPlayer);

        var row = new ConsistViewModel(consist);

        Assert.Equal(expected, row.Highlight);
    }

    [Fact]
    public void Route_CopiesTheRouteAndIndexesItsNameForSearch()
    {
        var route = TestData.Route("West Coast Main Line");

        var row = new RouteViewModel(route);

        Assert.Same(route, row.Model);
        Assert.Equal(route.Id, row.Id);
        Assert.Equal("West Coast Main Line", row.Name);
        Assert.Equal("west coast main line", row.SearchIndex);
        Assert.Equal(route.DirectoryPath, row.DirectoryPath);
        Assert.Equal(route.RoutePropertiesPath, row.RoutePropertiesPath);
        Assert.Equal(route.PackagingType, row.PackagingType);
    }

    [Fact]
    public void ScenarioRow_RefreshPlayerInfo_PicksUpTheScenariosLatestInfo()
    {
        var scenario = TestData.Scenario();
        var row = new ScenarioRowViewModel(scenario);
        var changed = new List<string?>();
        row.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        var updated = TestData.PlayerInfo(score: 90);

        scenario.SetPlayerInfo(updated);
        row.RefreshPlayerInfo();

        Assert.Same(updated, row.PlayerInfo);
        Assert.Contains(nameof(ScenarioRowViewModel.PlayerInfo), changed);
    }

    [Theory]
    [InlineData("CompletedSuccessfully", true, false)]
    [InlineData("CompletedFailed", false, true)]
    [InlineData("CompletedFailedConsist", false, true)]
    [InlineData("NotCompleted", false, false)]
    [InlineData("", false, false)]
    public void ScenarioRow_TellsFailedScenariosFromThoseNotCompleted(string completion, bool isCompleted, bool isFailed)
    {
        var row = ScenarioRow(completion, score: 0, medals: 0);

        Assert.Equal(isCompleted, row.IsCompleted);
        Assert.Equal(isFailed, row.IsFailed);
    }

    [Theory]
    [InlineData(0, 0, false, ScenarioMedal.None)]
    [InlineData(120, 0, true, ScenarioMedal.None)]
    [InlineData(520, 1, true, ScenarioMedal.Bronze)]
    [InlineData(689, 2, true, ScenarioMedal.Silver)]
    [InlineData(1000, 3, true, ScenarioMedal.Gold)]
    [InlineData(1000, 4, true, ScenarioMedal.None)]
    public void ScenarioRow_ShowsTheScoreAndMedal(int score, int medals, bool hasScore, ScenarioMedal expected)
    {
        var row = ScenarioRow("CompletedSuccessfully", score, medals);

        Assert.Equal(hasScore, row.HasScore);
        Assert.Equal(expected, row.Medal);
    }

    [Fact]
    public void ScenarioRow_RefreshPlayerInfo_UpdatesTheResult()
    {
        var row = ScenarioRow("NotCompleted", score: 0, medals: 0);
        var changed = new List<string?>();
        row.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        row.Scenario.SetPlayerInfo(TestData.PlayerInfo(score: 90));
        row.RefreshPlayerInfo();

        Assert.Contains(nameof(ScenarioRowViewModel.Result), changed);
        Assert.Contains(nameof(ScenarioRowViewModel.IsFailed), changed);
        Assert.Contains(nameof(ScenarioRowViewModel.HasScore), changed);
        Assert.Contains(nameof(ScenarioRowViewModel.Medal), changed);
    }

    private static ScenarioRowViewModel ScenarioRow(string completion, int score, int medals)
    {
        var scenario = TestData.Scenario();

        scenario.SetPlayerInfo(new ScenarioPlayerInfo
        {
            ScenarioId = scenario.Id,
            Score = score,
            Completion = completion,
            MedalsAwarded = medals,
        });

        return new ScenarioRowViewModel(scenario);
    }

    [Fact]
    public void Route_UpdateReplacesTheModelAndName()
    {
        var route = new RouteViewModel(TestData.Route());
        var renamed = route.Model with { Name = "WCML South" };

        route.Update(renamed);

        Assert.Same(renamed, route.Model);
        Assert.Equal("WCML South", route.Name);
        Assert.Equal("wcml south", route.SearchIndex);
    }
}
