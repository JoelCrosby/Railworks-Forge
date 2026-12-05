using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Tests;

internal sealed class EmptyScenarioDatabase : IScenarioDatabaseService
{
    public event Action? Updated
    {
        add { }
        remove { }
    }

    public event Action? StatusChanged
    {
        add { }
        remove { }
    }

    public ScenarioProgressStatus Status => ScenarioProgressStatus.Initial;

    public Task Load(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public ScenarioPlayerInfo GetScenario(string id) => ScenarioPlayerInfo.Empty;
}
