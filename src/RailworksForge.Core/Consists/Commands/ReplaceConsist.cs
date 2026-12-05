using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Vehicles;

using Serilog;

namespace RailworksForge.Core.Consists.Commands;

public class ReplaceConsist : IConsistCommand
{
    private readonly ReplaceConsistRequest _request;

    public ReplaceConsist(ReplaceConsistRequest request)
    {
        _request = request;
    }

    private const int MaxParallelConversions = 4;

    public async Task Run(ConsistCommandContext context)
    {
        await WarmBlueprintDocuments();
        await GetUpdatedScenario(context);

        GetUpdatedScenarioProperties(context);
    }

    // Each distinct blueprint is converted once up front; the per-vehicle lookups afterwards hit the Serz cache.
    private async Task WarmBlueprintDocuments()
    {
        var distinctEntries = _request.PreloadConsist.ConsistEntries.DistinctBy(entry => entry.Blueprint).ToList();
        var options = new ParallelOptions { MaxDegreeOfParallelism = MaxParallelConversions };

        await Parallel.ForEachAsync(distinctEntries, options, async (entry, _) => await entry.GetXmlDocument());
    }

    private async Task GetUpdatedScenario(ConsistCommandContext context)
    {
        var document = context.ScenarioDocument;

        var target = _request.Target;
        var preload = _request.PreloadConsist;
        var generation = VehicleGeneration.For(document);

        foreach (var consist in target.GetConsists())
        {
            var serviceConsist = Consist.GetServiceConsist(document, consist);

            if (serviceConsist is null)
            {
                throw new Exception("unable to find scenario consist");
            }

            var railVehicles = serviceConsist.QuerySelector("RailVehicles");

            if (railVehicles is null)
            {
                Log.Warning("unable to find rail vehicles in scenario document");
                continue;
            }

            var blueprintNodes = serviceConsist.QuerySelectorAll("RailVehicles cOwnedEntity");

            if (blueprintNodes.FirstOrDefault()?.Clone() is not IElement firstBlueprint)
            {
                throw new Exception("unable to clone first blueprint");
            }

            var selectedConsistLength = preload.ConsistEntries.Count;
            var previousNumbers = blueprintNodes.Select(node => node.SelectTextContent("UniqueNumber")).ToList();
            var numberChanges = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var node in blueprintNodes)
            {
                node.RemoveFromParent();
            }

            foreach (var number in previousNumbers)
            {
                generation.Numbers.Release(number);
            }

            var cDriver = serviceConsist.QuerySelector("Driver cDriver");

            var previousVehicle = firstBlueprint;
            var initialRv = cDriver?.QuerySelector("InitialRV");

            if (initialRv is not null)
            {
                foreach (var child in initialRv.Children.ToList())
                {
                    child.RemoveFromParent();
                }
            }

            for (var i = 0; i < selectedConsistLength; i++)
            {
                var consistVehicle = preload.ConsistEntries[i];
                var previousNumber = i < previousNumbers.Count ? previousNumbers[i] : null;
                var railVehicle = await AddConsistVehicle(consistVehicle, generation, previousVehicle, previousNumber);

                if (railVehicle is null)
                {
                    throw new Exception("failed to create rail vehicle for consist");
                }

                var e = document.CreateXmlElement("e");
                e.SetAttribute(Utilities.NS, "d:type", "cDeltaString");
                e.SetTextContent(railVehicle.Number);

                initialRv?.AppendChild(e);

                var element = railVehicle.Element;

                if (element is null)
                {
                    throw new Exception("could not find body in rail vehicle element");
                }

                railVehicles.AppendChild(element);
                previousVehicle = element;

                var isRenumbered = !string.IsNullOrEmpty(previousNumber) && previousNumber != railVehicle.Number;

                if (isRenumbered)
                {
                    numberChanges.TryAdd(previousNumber!, railVehicle.Number);
                }
            }

            // Vehicles are matched by position, so instructions that targeted a replaced vehicle follow its replacement.
            ServiceVehicleUpdates.RenameInstructionTargets(document, numberChanges);

            var removedNumbers = previousNumbers.Skip(selectedConsistLength).ToList();

            WarnAboutOrphanedInstructionTargets(document, consist, removedNumbers);
        }
    }

    // A shorter replacement has no vehicle to take over the rear vehicles' numbers, so instructions that targeted them
    // are left pointing at vehicles that no longer exist. There is no right vehicle to retarget them to.
    private static void WarnAboutOrphanedInstructionTargets(IDocument document, Consist consist, List<string> removedNumbers)
    {
        var orphanedNumbers = ServiceVehicleUpdates.FindOrphanedInstructionTargets(document, removedNumbers);

        if (orphanedNumbers.Count is 0)
        {
            return;
        }

        Log.Warning(
            "Replacing {Service} removed vehicles {Numbers} that instructions still target",
            consist.ServiceName,
            orphanedNumbers);
    }

    private void GetUpdatedScenarioProperties(ConsistCommandContext context)
    {
        var document = context.ScenarioPropertiesDocument;

        var target = _request.Target;
        var preload = _request.PreloadConsist;

        foreach (var consist in target.GetConsists())
        {
            var serviceElement = document
                .QuerySelectorAll("sDriverFrontEndDetails")
                .QueryByTextContent("ServiceName Key", consist.ServiceId);

            if (serviceElement is null)
            {
                Log.Warning("could not find service {Service} in scenario properties file", consist.ServiceName);
                continue;
            }

            UpdateBlueprint(serviceElement, preload);
            UpdateFilePath(serviceElement, preload);

            foreach (var entry in preload.ConsistEntries)
            {
                UpdateBlueprintElements(document, entry.Blueprint);

                if (entry.Reskin is {} reskin)
                {
                    UpdateBlueprintElements(document, reskin);
                }
            }
        }
    }

    private static void UpdateBlueprint(IElement serviceElement, PreloadConsist preload)
    {
        serviceElement.UpdateTextElement("LocoName Key", Guid.NewGuid().ToString());
        serviceElement.UpdateTextElement("LocoName English", preload.LocomotiveName);
        serviceElement.UpdateTextElement("LocoBP iBlueprintLibrary-cAbsoluteBlueprintID BlueprintID", preload.Blueprint.BlueprintId);
        serviceElement.UpdateTextElement("LocoBP iBlueprintLibrary-cAbsoluteBlueprintID BlueprintSetID iBlueprintLibrary-cBlueprintSetID Provider", preload.Blueprint.BlueprintSetIdProvider);
        serviceElement.UpdateTextElement("LocoBP iBlueprintLibrary-cAbsoluteBlueprintID BlueprintSetID iBlueprintLibrary-cBlueprintSetID Product", preload.Blueprint.BlueprintSetIdProduct);

        if (preload.EngineType is not LocoClass.Unknown)
        {
            serviceElement.UpdateTextElement("LocoClass", LocoClassUtils.ToLongFormString(preload.EngineType));
        }

        serviceElement.UpdateTextElement("LocoAuthor", preload.Blueprint.BlueprintSetIdProvider);
    }

    private static void UpdateFilePath(IElement serviceElement, PreloadConsist preload)
    {
        if (serviceElement.QuerySelector("FilePath") is not { } filePath)
        {
            return;
        }

        var parts = preload.Blueprint.BlueprintId.Split('\\');
        var partsWithoutFilename = parts[..^1];
        var blueprintDirectory = string.Join('\\', partsWithoutFilename);
        var packagedPath = $@"{preload.Blueprint.BlueprintSetIdProvider}\{preload.Blueprint.BlueprintSetIdProduct}\{blueprintDirectory}";

        filePath.SetTextContent(packagedPath);
    }

    private static void UpdateBlueprintElements(IDocument document, Blueprint blueprint)
    {
        document.UpdateBlueprintSetCollection(blueprint, "RBlueprintSetPreLoad");
        document.UpdateBlueprintSetCollection(blueprint, "RequiredSet");
    }

    private static async Task<GeneratedVehicle> AddConsistVehicle(
        ConsistEntry consistVehicle,
        VehicleGeneration generation,
        IElement scenarioNode,
        string? previousNumber)
    {
        var vehicleDocument = await consistVehicle.GetXmlDocument();
        var scenarioConsist = ScenarioConsist.ParseConsist(
            vehicleDocument,
            consistVehicle.Blueprint,
            consistVehicle.Reskin);

        return await VehicleGenerator.GenerateVehicle(
            generation,
            scenarioNode,
            scenarioConsist,
            consistVehicle.Flipped,
            previousNumber);
    }
}
