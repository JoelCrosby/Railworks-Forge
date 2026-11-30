using RailworksForge.Core.Common;
using RailworksForge.Core.Content;

namespace RailworksForge.Core.Vehicles;

public sealed class VehicleIndexService(IContentOriginService origins) : IVehicleIndexService
{
    private readonly Dictionary<string, VehicleIndex> _indexes = new(StringComparer.Ordinal);

    public IVehicleIndex GetCurrentIndex()
    {
        var assetsPath = Paths.GetAssetsDirectory();

        lock (_indexes)
        {

            if (!_indexes.TryGetValue(assetsPath, out var index))
            {
                index = new VehicleIndex(assetsPath, Paths.GetCacheFolder(), origins);
                _indexes.Add(assetsPath, index);
            }

            return index;
        }
    }
}
