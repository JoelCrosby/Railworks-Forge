using RailworksForge.Core.Assets;
using RailworksForge.Core.Serialization;

namespace RailworksForge.Core.Vehicles;

// A blueprint is a vehicle when its first node names an engine, wagon or tender, which the header alone tells
// without converting the whole file.
internal static class VehicleBlueprints
{
    // The vehicle's type, or null for any other blueprint. Throws InvalidDataException for a file that isn't serz.
    public static BlueprintType? ReadVehicleType(byte[] data)
    {
        var reader = new SerzReader(data);
        var hasHeader = reader.Read() && reader.Kind == SerzNodeKind.Open && reader.Name == "cBlueprintLoader"
            && reader.Read() && reader.Kind == SerzNodeKind.Open && reader.Name == "Blueprint"
            && reader.Read() && reader.Kind == SerzNodeKind.Open;

        if (!hasHeader)
        {
            return null;
        }

        return reader.Name switch
        {
            "cEngine" or "cEngineBlueprint" => BlueprintType.Engine,
            "cWagon" or "cWagonBlueprint" => BlueprintType.Wagon,
            "cTender" or "cTenderBlueprint" => BlueprintType.Tender,
            _ => null,
        };
    }
}
