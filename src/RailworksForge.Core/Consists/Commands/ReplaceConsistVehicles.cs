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

        var generation = VehicleGeneration.For(document);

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
            var isLeadVehicle = IsLeadVehicle(railVehicle, replacement.Target);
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
            generation.Numbers.Release(previousNumber);

            var numberChanged = !string.IsNullOrEmpty(previousNumber) && previousNumber != generated.Number;

            if (numberChanged)
            {
                ServiceVehicleUpdates.RenameInitialVehicleNumber(serviceConsist, previousNumber, generated.Number);
                ServiceVehicleUpdates.RenameInstructionTargets(document, previousNumber, generated.Number);
            }

            ServiceVehicleUpdates.AddRequiredBlueprintSet(context.ScenarioPropertiesDocument, blueprint);

            if (isLeadVehicle)
            {
                ServiceVehicleUpdates.UpdateLeadVehicle(context.ScenarioPropertiesDocument, _request.Consist, replacement.Replacement);
            }
        }
    }

    // A propelled consist leads with the engine at its rear, which the consist has already worked out.
    private bool IsLeadVehicle(IElement railVehicle, ConsistRailVehicle target)
    {
        if (_request.Consist.LeadVehicle is { } leadVehicle)
        {
            return leadVehicle.Element.Id == target.Id;
        }

        return railVehicle.ParentElement?.FirstElementChild == railVehicle;
    }
}
