namespace RailworksForge.Core.Scenarios;

public enum ScenarioProgressState
{
    NotStarted,
    Loading,
    Loaded,
    NoDatabase,
    Failed,
}

public sealed record ScenarioProgressStatus
{
    public static readonly ScenarioProgressStatus Initial = new() { State = ScenarioProgressState.NotStarted };

    public required ScenarioProgressState State { get; init; }

    // Stays true while a reload runs or fails, since the progress read before it is kept.
    public bool HasProgress { get; init; }

    public bool IsRetry { get; init; }

    public DateTime? RecordedAt { get; init; }

    public DateTime? LoadedAt { get; init; }

    public Exception? Exception { get; init; }
}
