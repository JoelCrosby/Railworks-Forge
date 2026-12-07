using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Vehicles;

using Serilog;

namespace RailworksForge.Core.Consists.Commands;

public static class ServiceVehicleUpdates
{
    public static void AddRequiredBlueprintSet(IDocument scenarioPropertiesDocument, Blueprint blueprint)
    {
        scenarioPropertiesDocument.UpdateBlueprintSetCollection(blueprint, "RBlueprintSetPreLoad");
        scenarioPropertiesDocument.UpdateBlueprintSetCollection(blueprint, "RequiredSet");
    }

    public static void UpdateLeadVehicle(IDocument scenarioPropertiesDocument, Consist consist, RollingStockEntry vehicle)
    {
        var serviceElement = scenarioPropertiesDocument
            .QuerySelectorAll("sDriverFrontEndDetails")
            .QueryByTextContent("ServiceName Key", consist.ServiceId);

        if (serviceElement is null)
        {
            Log.Warning("Could not find service {Service} in scenario properties file", consist.ServiceName);
            return;
        }

        UpdateLeadBlueprint(serviceElement, vehicle);
        UpdateLeadFilePath(serviceElement, vehicle);
    }

    public static async Task UpdateLeadVehicleFrom(IDocument scenarioPropertiesDocument, Consist consist, IElement railVehicle)
    {
        const string absoluteBlueprintId = "BlueprintID iBlueprintLibrary-cAbsoluteBlueprintID";

        var blueprint = new Blueprint
        {
            BlueprintSetIdProvider = railVehicle.SelectTextContent($"{absoluteBlueprintId} iBlueprintLibrary-cBlueprintSetID Provider"),
            BlueprintSetIdProduct = railVehicle.SelectTextContent($"{absoluteBlueprintId} iBlueprintLibrary-cBlueprintSetID Product"),
            BlueprintId = railVehicle.SelectTextContent($"{absoluteBlueprintId} BlueprintID"),
        };

        var vehicleDocument = await blueprint.GetXmlDocument();
        var leadVehicle = RollingStockEntry.Parse(vehicleDocument.DocumentElement, blueprint);

        UpdateLeadVehicle(scenarioPropertiesDocument, consist, leadVehicle);
    }

    public static async Task UpdateLeadIfChanged(ConsistCommandContext context, Consist consist, IElement railVehicles, IElement? previousLead)
    {
        var lead = ConsistVehicleElements.GetLeadVehicle(railVehicles);
        var leadChanged = lead is not null && lead != previousLead;

        if (leadChanged)
        {
            await UpdateLeadVehicleFrom(context.ScenarioPropertiesDocument, consist, lead!);
        }
    }

    public static void AppendInitialVehicleNumber(IDocument scenarioDocument, IElement serviceConsist, string number)
    {
        if (serviceConsist.QuerySelector("Driver cDriver InitialRV") is not { } initialRv)
        {
            return;
        }

        var entry = scenarioDocument.CreateXmlElement("e");
        entry.SetAttribute(Utilities.NS, "d:type", "cDeltaString");
        entry.SetTextContent(number);

        initialRv.AppendChild(entry);
    }

    // Numbers aren't unique (wagons often share one), so only a single entry in the edited consist is touched.
    public static void RemoveInitialVehicleNumber(IElement serviceConsist, string number)
    {
        FindInitialVehicleNumber(serviceConsist, number)?.Remove();
    }

    public static void RenameInitialVehicleNumber(IElement serviceConsist, string previousNumber, string number)
    {
        FindInitialVehicleNumber(serviceConsist, previousNumber)?.SetTextContent(number);
    }

    // Instructions target vehicles by number and can live on any driver (e.g. a loco collecting wagons from a static
    // consist), so they are renamed across the scenario — but only when no other vehicle still has the old number.
    public static void RenameInstructionTargets(IDocument scenarioDocument, string previousNumber, string number)
    {
        var numberChanges = new Dictionary<string, string>(StringComparer.Ordinal) { [previousNumber] = number };

        RenameInstructionTargets(scenarioDocument, numberChanges);
    }

    // Applied in one pass, so a target renamed to a number that is itself being renamed is not renamed twice.
    public static void RenameInstructionTargets(IDocument scenarioDocument, Dictionary<string, string> numberChanges)
    {
        if (numberChanges.Count is 0)
        {
            return;
        }

        var numbersStillInUse = scenarioDocument
            .QuerySelectorAll("RailVehicles cOwnedEntity UniqueNumber")
            .Select(element => element.TextContent)
            .ToHashSet(StringComparer.Ordinal);

        var instructionTargets = scenarioDocument.QuerySelectorAll("cDriverInstructionTarget RailVehicleNumber e");

        foreach (var entry in instructionTargets)
        {
            var previousNumber = entry.TextContent;
            var isRenamed = numberChanges.TryGetValue(previousNumber, out var number);
            var isStillInUse = numbersStillInUse.Contains(previousNumber);

            if (isRenamed && !isStillInUse)
            {
                entry.SetTextContent(number!);
            }
        }
    }

    public static List<string> FindOrphanedInstructionTargets(IDocument scenarioDocument, IEnumerable<string> numbers)
    {
        var numbersStillInUse = scenarioDocument
            .QuerySelectorAll("RailVehicles cOwnedEntity UniqueNumber")
            .Select(element => element.TextContent)
            .ToHashSet(StringComparer.Ordinal);

        var targetedNumbers = scenarioDocument
            .QuerySelectorAll("cDriverInstructionTarget RailVehicleNumber e")
            .Select(element => element.TextContent)
            .ToHashSet(StringComparer.Ordinal);

        return numbers
            .Where(number => !string.IsNullOrEmpty(number))
            .Where(number => targetedNumbers.Contains(number) && !numbersStillInUse.Contains(number))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    // The numbers that driver instructions target and that no vehicle would carry once the given vehicles are removed.
    // Instructions inside a removed consist go with it, so they don't count.
    public static List<string> FindTargetsOrphanedByRemoving(
        IDocument scenarioDocument,
        IReadOnlyCollection<IElement> removedVehicles,
        IReadOnlyCollection<IElement> removedConsists)
    {
        var removed = removedVehicles.ToHashSet();
        var numbersStillInUse = scenarioDocument
            .QuerySelectorAll("RailVehicles > cOwnedEntity")
            .Where(vehicle => !removed.Contains(vehicle))
            .Select(vehicle => vehicle.SelectTextContent("UniqueNumber"))
            .ToHashSet(StringComparer.Ordinal);

        var targetedNumbers = scenarioDocument
            .QuerySelectorAll("cDriverInstructionTarget RailVehicleNumber e")
            .Where(target => !removedConsists.Any(consist => consist.Contains(target)))
            .Select(target => target.TextContent)
            .ToHashSet(StringComparer.Ordinal);

        return removedVehicles
            .Select(vehicle => vehicle.SelectTextContent("UniqueNumber"))
            .Where(number => !string.IsNullOrEmpty(number))
            .Where(number => targetedNumbers.Contains(number) && !numbersStillInUse.Contains(number))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static IElement? FindInitialVehicleNumber(IElement serviceConsist, string number)
    {
        return serviceConsist
            .QuerySelectorAll("Driver cDriver InitialRV e")
            .FirstOrDefault(entry => entry.TextContent == number);
    }

    private static void UpdateLeadBlueprint(IElement serviceElement, RollingStockEntry vehicle)
    {
        serviceElement.UpdateTextElement("LocoName Key", Guid.NewGuid().ToString());
        serviceElement.UpdateTextElement("LocoName English", vehicle.LocomotiveName);
        serviceElement.UpdateTextElement("LocoBP iBlueprintLibrary-cAbsoluteBlueprintID BlueprintID", vehicle.Blueprint.BlueprintId);
        serviceElement.UpdateTextElement("LocoBP iBlueprintLibrary-cAbsoluteBlueprintID BlueprintSetID iBlueprintLibrary-cBlueprintSetID Provider", vehicle.Blueprint.BlueprintSetIdProvider);
        serviceElement.UpdateTextElement("LocoBP iBlueprintLibrary-cAbsoluteBlueprintID BlueprintSetID iBlueprintLibrary-cBlueprintSetID Product", vehicle.Blueprint.BlueprintSetIdProduct);
        serviceElement.UpdateTextElement("LocoAuthor", vehicle.Blueprint.BlueprintSetIdProvider);
    }

    private static void UpdateLeadFilePath(IElement serviceElement, RollingStockEntry vehicle)
    {
        if (serviceElement.QuerySelector("FilePath") is not { } filePath)
        {
            return;
        }

        var parts = vehicle.Blueprint.BlueprintId.Split('\\');
        var partsWithoutFilename = parts[..^1];
        var blueprintDirectory = string.Join('\\', partsWithoutFilename);
        var packagedPath = $@"{vehicle.Blueprint.BlueprintSetIdProvider}\{vehicle.Blueprint.BlueprintSetIdProduct}\{blueprintDirectory}";

        filePath.SetTextContent(packagedPath);
    }
}
