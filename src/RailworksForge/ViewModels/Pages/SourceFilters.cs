using RailworksForge.Core.Content;

namespace RailworksForge.ViewModels;

public static class SourceFilters
{
    public static bool Matches(SourceFilter filter, ContentOrigin origin)
    {
        return filter switch
        {
            SourceFilter.Dlc => origin.Source is ContentSource.Dlc,
            SourceFilter.Workshop => origin.Source is ContentSource.Workshop,
            SourceFilter.Other => origin.Source is ContentSource.None,
            _ => true,
        };
    }
}
