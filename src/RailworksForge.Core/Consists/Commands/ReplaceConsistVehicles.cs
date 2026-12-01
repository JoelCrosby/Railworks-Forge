using AngleSharp.Dom;

using RailworksForge.Core.Extensions;
using RailworksForge.Core.Vehicles;

namespace RailworksForge.Core.Consists.Commands;

public class ReplaceConsistVehicles : IConsistCommand
{
    private readonly ReplaceVehiclesRequest _request;

    public ReplaceConsistVehicles(ReplaceVehiclesRequest request)
    {
        _request = request;
    }

    public async Task Run(ConsistCommandContext context)
    {
        var document = context.ScenarioDocument;

        var serviceConsist = Consist.GetServiceConsist(document, _request.Consist);

        if (serviceConsist is null)
        {
            throw new Exception("unable to find scenario consist");
        }

        var railVehicles = serviceConsist.QuerySelector("RailVehicles")
            ?? throw new Exception("unable to find rail vehicles in scenario consist");

        var generation = VehicleGeneration.For(document);
        var previousLead = ConsistVehicleElements.GetLeadVehicle(railVehicles);
        var replacedBy = new Dictionary<IElement, RollingStockEntry>();

        foreach (var replacement in _request.Replacements)
        {
            var railVehicle = serviceConsist
                .QuerySelectorAll("RailVehicles cOwnedEntity")
                .FirstOrDefault(el => el.GetAttribute("d:id") == replacement.Target.Id);

            if (railVehicle is null)
            {
                throw new Exception("unable to find rail vehicle in scenario document");
            }

            var blueprint = replacement.Replacement.Blueprint;
            var flipped = replacement.Target.Flipped;
            var previousNumber = railVehicle.SelectTextContent("UniqueNumber");

            var vehicleDocument = await blueprint.GetXmlDocument();
            var scenarioConsist = ScenarioConsist.ParseConsist(vehicleDocument, blueprint);
            var generated = await VehicleGenerator.GenerateVehicle(
                generation,
                railVehicle,
                scenarioConsist,
                flipped,
                previousNumber);

            railVehicle.Replace(generated.Element);
            replacedBy[generated.Element] = replacement.Replacement;
            generation.Numbers.Release(previousNumber);

            var numberChanged = !string.IsNullOrEmpty(previousNumber) && previousNumber != generated.Number;

            if (numberChanged)
            {
                ServiceVehicleUpdates.RenameInitialVehicleNumber(serviceConsist, previousNumber, generated.Number);
                ServiceVehicleUpdates.RenameInstructionTargets(document, previousNumber, generated.Number);
            }

            ServiceVehicleUpdates.AddRequiredBlueprintSet(context.ScenarioPropertiesDocument, blueprint);
        }

        await UpdateLead(context, railVehicles, previousLead, replacedBy);
    }

    // Worked out once every vehicle is replaced, since swapping an engine for a wagon (or back) can move the lead to
    // another vehicle. A replacement's own entry is used when it leads, so its blueprint isn't read again.
    private async Task UpdateLead(
        ConsistCommandContext context,
        IElement railVehicles,
        IElement? previousLead,
        Dictionary<IElement, RollingStockEntry> replacedBy)
    {
        var lead = ConsistVehicleElements.GetLeadVehicle(railVehicles);

        if (lead is null)
        {
            return;
        }

        if (replacedBy.TryGetValue(lead, out var replacement))
        {
            ServiceVehicleUpdates.UpdateLeadVehicle(context.ScenarioPropertiesDocument, _request.Consist, replacement);
            return;
        }

        await ServiceVehicleUpdates.UpdateLeadIfChanged(context, _request.Consist, railVehicles, previousLead);
    }
}
