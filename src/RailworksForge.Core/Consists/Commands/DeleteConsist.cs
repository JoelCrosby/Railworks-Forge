using AngleSharp.Dom;

using RailworksForge.Core.Extensions;

namespace RailworksForge.Core.Consists.Commands;

public class DeleteConsist : IConsistCommand
{
    private readonly TargetConsist _target;

    public DeleteConsist(TargetConsist target)
    {
        _target = target;
    }

    public Task Run(ConsistCommandContext context)
    {
        // A scenario the player has no train in can't be played.
        var deletesPlayerConsist = _target.GetConsists().Any(consist => consist.PlayerDriver);

        if (deletesPlayerConsist)
        {
            throw new InvalidOperationException("The player's consist can't be deleted.");
        }

        GetDeleteUpdatedScenario(context);
        GetDeleteScenarioProperties(context);

        return Task.CompletedTask;
    }

    private void GetDeleteUpdatedScenario(ConsistCommandContext context)
    {
        var document = context.ScenarioDocument;

        foreach (var consist in _target.GetConsists())
        {
            var consistElement = Consist.GetServiceConsist(document, consist);

            if (consistElement is null)
            {
                throw new Exception("unable to find scenario consist");
            }

            consistElement.RemoveFromParent();
        }
    }

    private void GetDeleteScenarioProperties(ConsistCommandContext context)
    {
        var document = context.ScenarioPropertiesDocument;

        foreach (var consist in _target.GetConsists())
        {
            var element = document
                .QuerySelectorAll("sDriverFrontEndDetails")
                .QueryByTextContent("ServiceName Key", consist.ServiceId);

            element?.RemoveFromParent();
        }
    }
}
