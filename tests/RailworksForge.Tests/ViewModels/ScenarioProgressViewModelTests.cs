using System.Globalization;

using Echoes;

using NSubstitute;

using RailworksForge.Core.Scenarios;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class ScenarioProgressViewModelTests
{
    private static readonly ScenarioProgressStatus Failed = new()
    {
        State = ScenarioProgressState.Failed,
        Exception = new IOException("Database locked"),
    };

    private readonly IScenarioDatabaseService _database = Fakes.ScenarioDatabase();
    private readonly ScenarioProgressViewModel _progress;

    public ScenarioProgressViewModelTests()
    {
        _progress = new ScenarioProgressViewModel(_database, Fakes.ImmediateDispatcher())
        {
            UpdatedDisplayTime = TimeSpan.FromMilliseconds(20),
        };
    }

    [Fact]
    public void FirstLoad_AwaitsProgressWithoutANotice()
    {
        Fakes.SetStatus(_database, new ScenarioProgressStatus { State = ScenarioProgressState.Loading });

        Assert.True(_progress.IsLoading);
        Assert.True(_progress.IsAwaitingProgress);
        Assert.True(_progress.IsCompletionUnknown);
        Assert.False(_progress.ShowsNotice);
    }

    [Fact]
    public async Task Loaded_ShowsTheUpdateBriefly()
    {
        Fakes.SetStatus(_database, new ScenarioProgressStatus
        {
            State = ScenarioProgressState.Loaded,
            HasProgress = true,
            LoadedAt = DateTime.UtcNow,
        });

        Assert.True(_progress.IsUpToDate);
        Assert.False(_progress.IsCompletionUnknown);
        await Wait.Until(() => !_progress.IsJustUpdated, "the update message to hide");
    }

    [Fact]
    public void NoDatabase_ShowsADismissibleNotice()
    {
        Fakes.SetStatus(_database, new ScenarioProgressStatus { State = ScenarioProgressState.NoDatabase });

        Assert.True(_progress.ShowsEmptyNotice);
        Assert.False(_progress.ShowsFailureNotice);
        Assert.False(_progress.IsCompletionUnknown);

        _progress.DismissCommand.Execute(null);

        Assert.False(_progress.ShowsNotice);
        Assert.True(_progress.IsEmpty);
    }

    [Fact]
    public void DismissedFailure_KeepsItsStateAndCanBeShownAgain()
    {
        Fakes.SetStatus(_database, Failed);

        _progress.DismissCommand.Execute(null);

        Assert.False(_progress.ShowsNotice);
        Assert.True(_progress.IsUnavailable);

        _progress.ShowNoticeCommand.Execute(null);

        Assert.True(_progress.ShowsUnavailableNotice);
    }

    [Fact]
    public void NewFailure_ShowsAgainAfterAnEarlierOneWasDismissed()
    {
        Fakes.SetStatus(_database, Failed);
        _progress.DismissCommand.Execute(null);

        Fakes.SetStatus(_database, Failed with { Exception = new IOException("Still locked") });

        Assert.True(_progress.ShowsUnavailableNotice);
    }

    [Fact]
    public void FailedUpdate_SaysWhenTheProgressShownIsFrom()
    {
        var previous = TranslationProvider.Culture;

        try
        {
            TranslationProvider.SetCulture(CultureInfo.GetCultureInfo("en-GB"));
            var recordedAt = new DateTime(2020, 9, 28, 11, 10, 0, DateTimeKind.Local);

            Fakes.SetStatus(_database, Failed with { HasProgress = true, RecordedAt = recordedAt.ToUniversalTime() });

            Assert.True(_progress.ShowsOutOfDateNotice);
            Assert.False(_progress.ShowsUnavailableNotice);
            Assert.Contains("28 September 2020", _progress.NoticeDescription);
            Assert.Contains("11:10", _progress.NoticeDescription);
        }
        finally
        {
            TranslationProvider.SetCulture(previous);
        }
    }

    [Fact]
    public void AccessDenied_IsDescribedAsSuch()
    {
        Fakes.SetStatus(_database, Failed with { Exception = new UnauthorizedAccessException() });

        Assert.Equal(Strings.error_access_denied.CurrentValue, _progress.NoticeDescription);
    }

    [Fact]
    public void UnreadableDatabase_IsNotBlamedOnTheFileBeingInUse()
    {
        Fakes.SetStatus(_database, Failed with { Exception = new InvalidDataException() });

        Assert.Equal(Strings.scenario_progress_unreadable.CurrentValue, _progress.NoticeDescription);
    }

    [Fact]
    public void RetryingAFailedUpdate_StaysOutOfDateUntilItLoads()
    {
        var retrying = new ScenarioProgressStatus
        {
            State = ScenarioProgressState.Loading,
            HasProgress = true,
            IsRetry = true,
        };

        Fakes.SetStatus(_database, retrying);

        Assert.True(_progress.IsOutOfDate);
        Assert.False(_progress.IsUpToDate);
        Assert.False(_progress.ShowsNotice);

        Fakes.SetStatus(_database, retrying with { State = ScenarioProgressState.Loaded, IsRetry = false });

        Assert.True(_progress.IsUpToDate);
    }

    [Fact]
    public async Task Retry_LoadsAgain()
    {
        await _progress.LoadCommand.ExecuteAsync(null);

        await _database.Received(1).Load(Arg.Any<CancellationToken>());
    }
}
