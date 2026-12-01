using System.Globalization;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Consists;
using RailworksForge.Core.Extensions;

using Serilog;

namespace RailworksForge.Core.Vehicles;

public record GeneratedVehicle(IElement Element, string Number);

public class VehicleGenerator
{
    public static async Task<GeneratedVehicle> GenerateVehicle(
        VehicleGeneration generation,
        IElement prevElem,
        ScenarioConsist vehicle,
        bool flipped,
        string? fallbackNumber = null)
    {
        var xml = VehicleTemplates.GetXml(vehicle.BlueprintType);
        var doc = await XmlParser.ParseDocumentAsync(xml);
        var cOwnedEntity = doc.DocumentElement;

        if (cOwnedEntity is null)
        {
            throw new Exception("could not find root element for vehicle type");
        }

        var typeSpecificElement = vehicle.BlueprintType switch
        {
            BlueprintType.Engine => cOwnedEntity.QuerySelector("Component cEngine"),
            BlueprintType.Wagon => cOwnedEntity.QuerySelector("Component cWagon"),
            BlueprintType.Tender => cOwnedEntity.QuerySelector("Component cTender"),
            _ =>  throw new Exception("encountered unknown vehicle type"),
        };

        if (typeSpecificElement is null)
        {
            throw new Exception("could not find type specific element for vehicle type");
        }

        var document = generation.Document;

        AddFollowers(prevElem, typeSpecificElement);
        AddEntityContainers(document, vehicle, cOwnedEntity);
        AddCargoComponents(document, vehicle, cOwnedEntity);

        UpdateComponentCpos(prevElem, vehicle, cOwnedEntity);
        UpdateEntityId(document, cOwnedEntity);
        UpdateBlueprintIds(vehicle, cOwnedEntity);
        UpdateFlipped(cOwnedEntity, flipped);
        UpdateMass(cOwnedEntity, vehicle);

        if (vehicle.IsReskin)
        {
            UpdateReskinBlueprintIds(vehicle, cOwnedEntity);
        }

        // The followers and position were copied from the previous vehicle along with their ids.
        generation.Ids.ReassignAll(cOwnedEntity);

        cOwnedEntity.UpdateTextElement("Name", vehicle.Name ?? string.Empty);

        var usedNumbers = generation.Numbers;
        var listedNumber = GetAvailableNumber(vehicle, usedNumbers);
        var number = vehicle.Number ?? listedNumber ?? NonEmpty(fallbackNumber) ?? GenerateNumber(usedNumbers);

        cOwnedEntity.UpdateTextElement("UniqueNumber", number);
        usedNumbers.Add(number);

        return new GeneratedVehicle(cOwnedEntity, number);
    }

    private static void UpdateMass(IElement cOwnedEntity, ScenarioConsist consist)
    {
        if (consist.Mass is not { } mass)
        {
            return;
        }

        cOwnedEntity.QuerySelector("TotalMass")?.SetFloatContent(mass);
    }

    private static string? NonEmpty(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    // Instructions find vehicles by number, so a vehicle with no number of its own gets one nothing else uses.
    private static string GenerateNumber(VehicleNumbers usedNumbers)
    {
        while (true)
        {
            var candidate = Random.Shared.Next(10000, 99999).ToString(CultureInfo.InvariantCulture);

            if (!usedNumbers.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    // Prefers a number no vehicle in the scenario has yet; wagons may share one, so a used number is the fallback.
    private static string? GetAvailableNumber(ScenarioConsist vehicle, VehicleNumbers usedNumbers)
    {
        var path = vehicle.NumberingListPath;

        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        var text = ReadNumberingList(path);

        if (text is null)
        {
            Log.Warning("Could not find numbering list {Path}", path);
            return null;
        }

        var document = XmlParser.ParseDocument(text);
        var numbers = document
            .QuerySelectorAll("cCSVItem Name")
            .Select(element => element.TextContent)
            .Where(number => !string.IsNullOrWhiteSpace(number))
            .ToList();

        if (numbers.Count is 0)
        {
            return null;
        }

        var unusedNumbers = numbers.Where(number => !usedNumbers.Contains(number)).ToList();
        var candidates = unusedNumbers.Count > 0 ? unusedNumbers : numbers;

        return candidates[Random.Shared.Next(candidates.Count)];
    }

    private static string? ReadNumberingList(string path)
    {
        var assetRelativePath = path.Replace('\\', '/') + ".dcsv";
        var filepath = Path.Join(Paths.GetAssetsDirectory(), assetRelativePath);

        if (Paths.GetActualPathFromInsensitive(filepath) is { } existingPath)
        {
            return File.ReadAllText(existingPath);
        }

        return GetCompressedNumberingList(assetRelativePath);
    }

    // The list's path starts with its provider and product, and archive entries are relative to the product folder.
    private static string? GetCompressedNumberingList(string assetRelativePath)
    {
        var pathParts = assetRelativePath.Split('/', 3, StringSplitOptions.RemoveEmptyEntries);
        var hasProductRelativePath = pathParts.Length is 3;

        if (!hasProductRelativePath)
        {
            return null;
        }

        var expectedProductDirectory = Path.Join(Paths.GetAssetsDirectory(), pathParts[0], pathParts[1]);
        var productDirectory = Paths.GetActualPathFromInsensitive(expectedProductDirectory);

        if (productDirectory is null)
        {
            return null;
        }

        var productRelativePath = pathParts[2];

        foreach (var productArchive in Paths.EnumerateArchives(productDirectory))
        {
            var entryPath = Archives.FindProductEntry(productDirectory, productArchive, productRelativePath);

            if (entryPath is null)
            {
                continue;
            }

            return Archives.TryGetTextFileContentFromPath(productArchive, entryPath);
        }

        return null;
    }

    private static void AddFollowers(IElement prevElem, IElement typeSpecificElement)
    {
        var followers = typeSpecificElement.QuerySelector("Followers");

        if (followers is null)
        {
            throw new Exception("could not find followers vehicle");
        }

        var prevFollowers = prevElem
            .QuerySelector("Component")?
            .QuerySelectorAll("Followers").FirstOrDefault()?
            .QuerySelectorAll("Network-cTrackFollower");

        if (prevFollowers is null)
        {
            throw new Exception("could not find previous followers vehicle");
        }

        foreach (var cTrackFollower in prevFollowers)
        {
            var newFollower = cTrackFollower.Clone();
            followers.AppendChild(newFollower);
        }
    }

    private static void AddEntityContainers(IDocument document, ScenarioConsist vehicle, IElement cOwnedEntity)
    {
        var cEntityContainer = cOwnedEntity.QuerySelector("Component cEntityContainer StaticChildrenMatrix");

        if (cEntityContainer is null) return;

        for (var i = 0; i < vehicle.EntityCount; i++)
        {
            var newNode = document.GenerateEntityContainerItem();
            cEntityContainer.AppendChild(newNode);
        }
    }

    private static void AddCargoComponents(IDocument document, ScenarioConsist vehicle, IElement cOwnedEntity)
    {
        var cCargoComponent = cOwnedEntity.QuerySelector("Component cCargoComponent InitialLevel");

        if (cCargoComponent is null) return;

        for (var i = 0; i < vehicle.CargoCount; i++)
        {
            var value = vehicle.CargoComponents[i].Value;
            var altEncoding = vehicle.CargoComponents[i].AltEncoding;

            var newNode = document.GenerateCargoComponentItem(value,altEncoding);

            cCargoComponent.AppendChild(newNode);
        }
    }

    private static void UpdateComponentCpos(IElement prevElem, ScenarioConsist vehicle, IElement cOwnedEntity)
    {
        var cPosOri = prevElem.QuerySelector("Component cPosOri")?.Clone();

        if (cPosOri is null)
        {
            throw new Exception("could not get the cPos from the previous vehicle");
        }

        var cAnimObjectRender = cOwnedEntity.QuerySelector("cAnimObjectRender");

        if (cAnimObjectRender is null)
        {
            throw new Exception("could not get cAnimObjectRender from template vehicle document");
        }

        cAnimObjectRender.InsertAfter(cPosOri);

        cOwnedEntity.QuerySelector("Name")?.SetTextContent(vehicle.Name ?? string.Empty);
    }

    private static void UpdateBlueprintIds(ScenarioConsist vehicle, IElement cOwnedEntity)
    {
        var cAbsoluteBlueprintId = cOwnedEntity
            .QuerySelector("BlueprintID iBlueprintLibrary-cAbsoluteBlueprintID");

        if (cAbsoluteBlueprintId is null) return;

        cAbsoluteBlueprintId
            .QuerySelector("BlueprintSetID iBlueprintLibrary-cBlueprintSetID Provider")?
            .SetTextContent(vehicle.BlueprintSetIdProvider);

        cAbsoluteBlueprintId
            .QuerySelector("BlueprintSetID iBlueprintLibrary-cBlueprintSetID Product")?
            .SetTextContent(vehicle.BlueprintSetIdProduct);

        cAbsoluteBlueprintId.QuerySelector("BlueprintID")?.SetTextContent(vehicle.BlueprintId);
    }

    private static void UpdateFlipped(IElement cOwnedEntity, bool flipped)
    {
        var value = flipped ? "1" : "0";

        cOwnedEntity.QuerySelector("Flipped")?.SetTextContent(value);
    }

    private static void UpdateEntityId(IDocument document, IElement cOwnedEntity)
    {
        var entityId = cOwnedEntity.QuerySelector("EntityID");
        entityId?.AppendChild(document.GenerateCGuid());
    }

    private static void UpdateReskinBlueprintIds(ScenarioConsist vehicle, IElement cOwnedEntity)
    {
        var reskinAbsoluteBlueprintId = cOwnedEntity
            .QuerySelector("ReskinBlueprintID iBlueprintLibrary-cAbsoluteBlueprintID");

        if (reskinAbsoluteBlueprintId is null) return;

        reskinAbsoluteBlueprintId
            .QuerySelector("BlueprintSetID iBlueprintLibrary-cBlueprintSetID Provider")?
            .SetTextContent(vehicle.ReskinBlueprintSetIdProvider!);

        reskinAbsoluteBlueprintId
            .QuerySelector("BlueprintSetID iBlueprintLibrary-cBlueprintSetID Product")?
            .SetTextContent(vehicle.ReskinBlueprintSetIdProduct!);

        reskinAbsoluteBlueprintId
            .QuerySelector("BlueprintID BlueprintID")?
            .SetTextContent(vehicle.ReskinBlueprintId!);
    }
}
