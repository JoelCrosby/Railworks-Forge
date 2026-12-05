using System.Globalization;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;

namespace RailworksForge.Core.Consists;

public class ScenarioConsist : Consist
{
    public string? Name { get; init; }

    public required BlueprintType BlueprintType { get; init; }

    public required int EntityCount { get; init; }

    public required List<CargoComponent> CargoComponents { get; init; }

    public int CargoCount => CargoComponents.Count;

    public bool IsReskin { get; init; }

    public string? ReskinBlueprintId { get; init; }

    public string? ReskinBlueprintSetIdProvider { get; init; }

    public string? ReskinBlueprintSetIdProduct { get; init; }

    public string? NumberingListPath { get; init; }

    public float? Mass { get; init; }

    public static ScenarioConsist ParseConsist(IDocument document, Blueprint blueprint, Blueprint? reskin = null)
    {
        var el = document.DocumentElement;

        if (el is null)
        {
            throw new Exception("could not find cBlueprintLoader element in document");
        }

        var consist = Consist.ParseConsist(el);

        var vehicleBlueprint = el.QuerySelector("Blueprint")?.FirstElementChild;
        var vehicleType = Utilities.ParseBlueprintType(vehicleBlueprint?.NodeName);
        var entityCount = el.QuerySelectorAll("cEntityContainerBlueprint-sChild").Length;
        var cargoComponents = GetCargoComponents(el);

        var nameElement = vehicleBlueprint?.ChildElement("Name") ?? vehicleBlueprint?.QuerySelector("Name");
        var name = nameElement?.SelectTextContent();
        var numberList = el.QuerySelector("NumberingList CsvFile")?.Text();
        var mass = ParseFloat(el.QuerySelector("Mass")?.TextContent);

        return new ScenarioConsist
        {
            Id = consist.Id,
            Name = name,
            LocomotiveName = consist.LocomotiveName,
            LocoAuthor = consist.LocoAuthor,
            LocoClass = consist.LocoClass,
            ServiceName = consist.ServiceName,
            PlayerDriver = consist.PlayerDriver,
            BlueprintId = blueprint.BlueprintId,
            BlueprintSetIdProduct = blueprint.BlueprintSetIdProduct,
            BlueprintSetIdProvider = blueprint.BlueprintSetIdProvider,
            BlueprintType = vehicleType,
            ServiceId = consist.ServiceId,
            EntityCount = entityCount,
            CargoComponents = cargoComponents,
            NumberingListPath = numberList,
            Mass = mass,
            IsReskin = reskin is not null,
            ReskinBlueprintId = reskin?.BlueprintId,
            ReskinBlueprintSetIdProvider = reskin?.BlueprintSetIdProvider,
            ReskinBlueprintSetIdProduct = reskin?.BlueprintSetIdProduct,
            SearchIndex = $"{consist.LocomotiveName} {consist.LocoAuthor} {consist.LocoClass} {consist.ServiceName}".ToLowerInvariant(),
            Vehicles = consist.Vehicles,
        };
    }

    private static List<CargoComponent> GetCargoComponents(IElement element)
    {
        var components = new List<CargoComponent>();
        var cargoDef = element.QuerySelector("CargoDef");

        if (cargoDef is null)
        {
            return components;
        }

        foreach (var cBulkCargoDef in cargoDef.Children)
        {
            var capacity = cBulkCargoDef.QuerySelector("Capacity");
            var component = capacity is null ? EmptyCargo : ParseCargoComponent(capacity);

            components.Add(component);
        }

        return components;
    }

    private static readonly CargoComponent EmptyCargo = new("0", PropertiesDocumentExtensions.EncodeFloat(0));

    private static CargoComponent ParseCargoComponent(IElement capacity)
    {
        var value = capacity.TextContent.Trim();
        var altEncoding = capacity.GetAttribute("d:alt_encoding");

        if (!string.IsNullOrEmpty(altEncoding))
        {
            return new CargoComponent(value, altEncoding);
        }

        var parsed = ParseFloat(value) ?? 0;
        var encoded = PropertiesDocumentExtensions.EncodeFloat(parsed);
        var invariantValue = parsed.ToString("R", CultureInfo.InvariantCulture);

        return new CargoComponent(invariantValue, encoded);
    }

    // Blueprint values are written with a '.' whatever the user's locale.
    private static float? ParseFloat(string? text)
    {
        var isNumber = float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value);

        return isNumber ? value : null;
    }
}

public record CargoComponent(string Value, string AltEncoding);
