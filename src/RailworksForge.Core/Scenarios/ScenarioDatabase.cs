namespace RailworksForge.Core.Scenarios;

public class ScenarioPlayerInfo
{
    public required string ScenarioId { get; init; }

    public required int Score { get; init; }

    public required string Completion { get; init; }

    public required int MedalsAwarded { get; init; }

    public static readonly ScenarioPlayerInfo Empty = new ()
    {
        ScenarioId = string.Empty,
        Score = 0,
        Completion = string.Empty,
        MedalsAwarded = 0,
    };
}

public class ScenarioDatabaseCache
{
    public required string Fingerprint { get; init; }

    // Missing from caches written by older versions.
    public DateTime? RecordedAt { get; init; }

    public required Dictionary<string, ScenarioPlayerInfo> Scenarios { get; init; }
}
