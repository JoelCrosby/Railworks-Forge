using RailworksForge.Core.Common;

namespace RailworksForge.Core.Routes;

// Serialises edits to a route's own files. A track replacement reads RouteProperties.xml before its slow conversion
// and writes it back afterwards, so a details edit made in between would otherwise be lost.
public static class RouteLocks
{
    private static readonly KeyedLocks Locks = new();

    public static Task<IDisposable> Acquire(Route route, CancellationToken cancellationToken = default)
    {
        return Locks.Acquire(route.Id, cancellationToken);
    }
}
