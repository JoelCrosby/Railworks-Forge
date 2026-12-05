namespace RailworksForge.Core.Backups;

public enum BackupReason
{
    Unknown = 0,
    ScenarioSave = 1,
    FileConversion = 2,
    RouteDetails = 3,
    TrackReplacement = 4,
    RouteImage = 5,
    BeforeRestore = 6,
    PackageInstall = 7,
}
