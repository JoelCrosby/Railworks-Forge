using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Serialization;

namespace RailworksForge.Core.Vehicles;

internal sealed record ScenarioRailVehicle(Blueprint Blueprint, string Name, BlueprintType BlueprintType);

// Streams a Scenario.bin for its rail vehicles alone. Building the consists' nodes reads every field of every vehicle,
// which made listing a large route's vehicles take seconds.
internal static class ScenarioRailVehicleReader
{
    public static List<ScenarioRailVehicle> Read(byte[] data, CancellationToken cancellationToken)
    {
        var reader = new SerzReader(data);
        var vehicles = new List<ScenarioRailVehicle>();
        var vehicle = new VehicleFields();
        var depth = 0;
        var railVehiclesDepth = -1;
        var entityDepth = -1;
        var blueprintDepth = -1;

        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var isInsideEntity = entityDepth >= 0;
            var isInsideBlueprint = blueprintDepth >= 0;

            switch (reader.Kind)
            {
                case SerzNodeKind.Open:
                    depth++;

                    var opensRailVehicles = railVehiclesDepth < 0 && reader.Name == "RailVehicles";
                    var opensEntity = railVehiclesDepth >= 0
                        && depth == railVehiclesDepth + 1
                        && reader.Name == "cOwnedEntity";
                    var opensComponent = isInsideEntity && depth == entityDepth + 2 && vehicle.Type is null;
                    var opensBlueprint = isInsideEntity && depth == entityDepth + 1 && reader.Name == "BlueprintID";

                    if (opensRailVehicles)
                    {
                        railVehiclesDepth = depth;
                    }
                    else if (opensEntity)
                    {
                        entityDepth = depth;
                        vehicle = new VehicleFields();
                    }
                    else if (opensComponent)
                    {
                        vehicle.Type = Utilities.ParseBlueprintType(reader.Name);
                    }
                    else if (opensBlueprint)
                    {
                        blueprintDepth = depth;
                    }

                    break;
                case SerzNodeKind.Close:
                    if (depth == blueprintDepth)
                    {
                        blueprintDepth = -1;
                    }
                    else if (depth == entityDepth)
                    {
                        AddVehicle(vehicles, vehicle);
                        entityDepth = -1;
                    }
                    else if (depth == railVehiclesDepth)
                    {
                        railVehiclesDepth = -1;
                    }

                    depth--;
                    break;
                case SerzNodeKind.Value when isInsideBlueprint:
                    // The first of each, as the reskin's ID follows in its own element.
                    switch (reader.Name)
                    {
                        case "Provider":
                            vehicle.Provider ??= reader.Value;
                            break;
                        case "Product":
                            vehicle.Product ??= reader.Value;
                            break;
                        case "BlueprintID":
                            vehicle.BlueprintId ??= reader.Value;
                            break;
                    }

                    break;
                case SerzNodeKind.Value when isInsideEntity && depth == entityDepth && reader.Name == "Name":
                    vehicle.Name ??= reader.Value;
                    break;
            }
        }

        return vehicles;
    }

    private static void AddVehicle(List<ScenarioRailVehicle> vehicles, VehicleFields fields)
    {
        if (string.IsNullOrWhiteSpace(fields.BlueprintId))
        {
            return;
        }

        var blueprint = new Blueprint
        {
            BlueprintSetIdProvider = fields.Provider ?? string.Empty,
            BlueprintSetIdProduct = fields.Product ?? string.Empty,
            BlueprintId = fields.BlueprintId,
        };

        vehicles.Add(
            new ScenarioRailVehicle(blueprint, fields.Name ?? string.Empty, fields.Type ?? BlueprintType.Unknown));
    }

    private sealed class VehicleFields
    {
        public string? Provider { get; set; }

        public string? Product { get; set; }

        public string? BlueprintId { get; set; }

        public string? Name { get; set; }

        public BlueprintType? Type { get; set; }
    }
}
