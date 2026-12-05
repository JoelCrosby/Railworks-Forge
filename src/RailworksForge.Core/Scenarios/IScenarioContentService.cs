namespace RailworksForge.Core.Scenarios;

public interface IScenarioContentService
{
    List<ScenarioContentStatus> CheckRequiredContent(IReadOnlyList<Scenario> scenarios, CancellationToken cancellationToken);

    Task<List<ScenarioContentStatus>> CheckAllContent(IReadOnlyList<Scenario> scenarios, IProgress<ScenarioContentProgress> progress, CancellationToken cancellationToken);
}
