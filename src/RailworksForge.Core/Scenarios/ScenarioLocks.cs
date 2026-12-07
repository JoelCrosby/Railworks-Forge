using RailworksForge.Core.Common;

namespace RailworksForge.Core.Scenarios;

// Serialises reads and writes of a scenario so a page loading it never parses a Scenario.bin mid-write.
public static class ScenarioLocks
{
    private static readonly KeyedLocks Locks = new();

    public static Task<IDisposable> Acquire(Scenario scenario, CancellationToken cancellationToken = default)
    {
        return Locks.Acquire(scenario.Id, cancellationToken);
    }
}
