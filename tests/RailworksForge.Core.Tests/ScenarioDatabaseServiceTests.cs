using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Tests;

public sealed class ScenarioDatabaseServiceTests : IDisposable
{
    private readonly DirectoryInfo _content = Directory.CreateTempSubdirectory("railworks-content-");
    private readonly DirectoryInfo _cache = Directory.CreateTempSubdirectory("railworks-cache-");
    private readonly ScenarioDatabaseService _service;
    private readonly List<ScenarioProgressStatus> _statuses = [];

    public ScenarioDatabaseServiceTests()
    {
        _service = CreateService();
        _service.StatusChanged += () => _statuses.Add(_service.Status);
    }

    private string DatabasePath => Path.Join(_content.FullName, "SDBCache.bin");

    public void Dispose()
    {
        _service.Dispose();
        _content.Delete(recursive: true);
        _cache.Delete(recursive: true);
    }

    [Fact]
    public async Task Load_ReportsLoadingThenLoaded()
    {
        WriteDatabase("CompletedSuccessfully");

        await _service.Load();

        var states = _statuses.Select(status => status.State);

        Assert.Equal([ScenarioProgressState.Loading, ScenarioProgressState.Loaded], states);
        Assert.True(_service.Status.HasProgress);
        Assert.Equal(File.GetLastWriteTimeUtc(DatabasePath), _service.Status.RecordedAt);
        Assert.Equal("CompletedSuccessfully", _service.GetScenario("scenario-one").Completion);
    }

    [Fact]
    public async Task Load_WithoutADatabase_ReportsThereIsNone()
    {
        await _service.Load();

        Assert.Equal(ScenarioProgressState.NoDatabase, _service.Status.State);
        Assert.False(_service.Status.HasProgress);
    }

    [Fact]
    public async Task Load_UnreadableDatabase_ReportsTheFailure()
    {
        WriteTruncatedDatabase();

        await _service.Load();

        Assert.Equal(ScenarioProgressState.Failed, _service.Status.State);
        Assert.IsType<InvalidDataException>(_service.Status.Exception);
        Assert.False(_service.Status.HasProgress);
    }

    [Fact]
    public async Task Load_FailedUpdate_KeepsTheEarlierProgress()
    {
        WriteDatabase("CompletedSuccessfully");
        await _service.Load();
        var recordedAt = _service.Status.RecordedAt;
        WriteTruncatedDatabase();

        await _service.Load();

        Assert.Equal(ScenarioProgressState.Failed, _service.Status.State);
        Assert.True(_service.Status.HasProgress);
        Assert.Equal(recordedAt, _service.Status.RecordedAt);
        Assert.Equal("CompletedSuccessfully", _service.GetScenario("scenario-one").Completion);
    }

    [Fact]
    public async Task Load_DatabaseGoneMissing_KeepsTheEarlierProgress()
    {
        WriteDatabase("CompletedSuccessfully");
        await _service.Load();
        File.Delete(DatabasePath);

        await _service.Load();

        Assert.Equal(ScenarioProgressState.Failed, _service.Status.State);
        Assert.True(_service.Status.HasProgress);
        Assert.Equal("CompletedSuccessfully", _service.GetScenario("scenario-one").Completion);
    }

    [Fact]
    public async Task Load_AfterAFailure_IsARetryUntilItLoads()
    {
        WriteTruncatedDatabase();
        await _service.Load();
        WriteDatabase("CompletedSuccessfully");
        _statuses.Clear();

        await _service.Load();

        Assert.Equal([true, false], _statuses.Select(status => status.IsRetry));
    }

    [Fact]
    public async Task Load_FailureAfterARestart_FallsBackToTheCachedProgress()
    {
        WriteDatabase("CompletedSuccessfully");
        await _service.Load();
        WriteTruncatedDatabase();
        using var restarted = CreateService();

        await restarted.Load();

        Assert.Equal(ScenarioProgressState.Failed, restarted.Status.State);
        Assert.True(restarted.Status.HasProgress);
        Assert.Equal(_service.Status.RecordedAt, restarted.Status.RecordedAt);
        Assert.Equal("CompletedSuccessfully", restarted.GetScenario("scenario-one").Completion);
    }

    [Fact]
    public async Task Load_RetriesADatabaseThatIsStillBeingWritten()
    {
        WriteTruncatedDatabase();
        using var service = CreateService(TimeSpan.FromMilliseconds(300));

        var load = service.Load();
        await Task.Delay(100);
        WriteDatabase("CompletedSuccessfully");
        await load;

        Assert.Equal(ScenarioProgressState.Loaded, service.Status.State);
    }

    [Fact]
    public async Task FailedFirstLoad_StillPicksUpLaterChanges()
    {
        WriteTruncatedDatabase();
        await _service.Load();
        Assert.Equal(ScenarioProgressState.Failed, _service.Status.State);
        var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _service.StatusChanged += () =>
        {
            if (_service.Status.State is ScenarioProgressState.Loaded)
            {
                loaded.TrySetResult();
            }
        };

        WriteDatabase("CompletedSuccessfully");

        await loaded.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("CompletedSuccessfully", _service.GetScenario("scenario-one").Completion);
    }

    private ScenarioDatabaseService CreateService(TimeSpan retryDelay = default)
    {
        return new ScenarioDatabaseService(() => _content.FullName, () => _cache.FullName) { RetryDelay = retryDelay };
    }

    private void WriteDatabase(string completion)
    {
        File.WriteAllBytes(DatabasePath, CreateDatabase(completion));
    }

    private void WriteTruncatedDatabase()
    {
        File.WriteAllBytes(DatabasePath, CreateDatabase("NotCompleted")[..^4]);
    }

    private static byte[] CreateDatabase(string completion)
    {
        return new SerzBuilder()
            .Open("cScenarioDatabase")
            .Scenario("scenario-one", 100, completion, 1)
            .Close("cScenarioDatabase")
            .Build();
    }
}
