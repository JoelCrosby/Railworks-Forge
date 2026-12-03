namespace RailworksForge.Core.Scenarios;

public interface IScenarioDatabaseService
{
    event Action? Updated;

    event Action? StatusChanged;

    ScenarioProgressStatus Status { get; }

    // Failures are reported through Status rather than thrown. Call it again to retry.
    Task Load(CancellationToken cancellationToken = default);

    ScenarioPlayerInfo GetScenario(string id);
}
