using System;

using Echoes;

using RailworksForge.Core.Backups;
using RailworksForge.Translations;
using RailworksForge.Util;

namespace RailworksForge.ViewModels;

public sealed class BackupItemViewModel(BackupArchive backup)
{
    private const int ListedFileLimit = 2;

    public BackupArchive Backup { get; } = backup;

    public string CreatedText { get; } = FormatCreatedAt(backup.CreatedAt);

    public string ReasonText { get; } = FormatReason(backup.Reason);

    public string DetailsText { get; } = string.Format(
        Strings.backup_summary.CurrentValue,
        FormatFiles(backup),
        FileSizeText.Format(backup.Size));

    public string FilesText { get; } = string.Join(Environment.NewLine, backup.Files);

    private static string FormatCreatedAt(DateTimeOffset createdAt)
    {
        var culture = TranslationProvider.Culture;
        var localTime = createdAt.ToLocalTime();
        var date = localTime.ToString("D", culture);
        var time = localTime.ToString("t", culture);

        return string.Format(Strings.backup_created_at.CurrentValue, date, time);
    }

    private static string FormatReason(BackupReason reason)
    {
        var text = reason switch
        {
            BackupReason.ScenarioSave => Strings.backup_reason_scenario_save,
            BackupReason.FileConversion => Strings.backup_reason_file_conversion,
            BackupReason.RouteDetails => Strings.backup_reason_route_details,
            BackupReason.TrackReplacement => Strings.backup_reason_track_replacement,
            BackupReason.RouteImage => Strings.backup_reason_route_image,
            BackupReason.BeforeRestore => Strings.backup_reason_before_restore,
            BackupReason.PackageInstall => Strings.backup_reason_package_install,
            _ => Strings.backup_reason_unknown,
        };

        return text.CurrentValue;
    }

    // A route backup holds one or two named files, which say more than a count does.
    private static string FormatFiles(BackupArchive backup)
    {
        var isShortList = backup.Files.Count <= ListedFileLimit;

        if (isShortList)
        {
            return string.Join(", ", backup.Files);
        }

        return string.Format(Strings.backup_file_count.CurrentValue, backup.Files.Count);
    }
}
