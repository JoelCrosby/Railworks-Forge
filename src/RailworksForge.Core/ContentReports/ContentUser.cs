namespace RailworksForge.Core.ContentReports;

public enum ContentUserKind
{
    RouteScenery,
    Scenario,
}

public sealed record ContentUser(ContentUserKind Kind, string Id, string Name);
