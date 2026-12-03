using System;
using System.Collections.Generic;
using System.Linq;

using RailworksForge.Core.Config;

using Serilog;

namespace RailworksForge.Services;

public class RecentRoutesService(ISettingsService settings) : IRecentRoutesService
{
    private const int MaxRecentRoutes = 6;

    public IReadOnlyList<string> GetRecentRouteIds()
    {
        return settings.Current.RecentRoutes;
    }

    // Opening a route matters more than remembering it, so a failed save is only logged.
    public void Record(string routeId)
    {
        try
        {
            Save(routeId);
        }
        catch (Exception exception)
        {
            Log.Warning(exception, "Could not save the recent routes");
        }
    }

    private void Save(string routeId)
    {
        settings.Update(current =>
        {
            var others = current.RecentRoutes.Where(id => id != routeId);
            var recent = others.Prepend(routeId).Take(MaxRecentRoutes).ToList();

            return current with { RecentRoutes = recent };
        });
    }
}
