using NSubstitute;

using RailworksForge.Core.Backups;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class RestoreBackupViewModelTests
{
    private const string BackupDirectory = "/config/backups/scenarios/e5f6a7b8";

    private readonly ILauncherService _launcher = Substitute.For<ILauncherService>();

    [Fact]
    public void SelectsTheNewestBackup()
    {
        var newest = Backup(BackupReason.ScenarioSave, 5);
        var older = Backup(BackupReason.BeforeRestore, 1);

        var dialog = CreateDialog(newest, older);

        Assert.Same(newest, dialog.SelectedBackup?.Backup);
        Assert.True(dialog.HasBackups);
        Assert.True(dialog.RestoreCommand.CanExecute(null));
    }

    [Fact]
    public void Restore_ClosesWithTheSelectedBackup()
    {
        var newest = Backup(BackupReason.ScenarioSave, 5);
        var older = Backup(BackupReason.BeforeRestore, 1);
        var dialog = CreateDialog(newest, older);
        object? result = null;
        dialog.CloseRequested += closed => result = closed;

        dialog.SelectedBackup = dialog.Backups[1];
        dialog.RestoreCommand.Execute(null);

        Assert.Same(older, result);
    }

    [Fact]
    public void WithoutBackups_CannotRestore()
    {
        var dialog = CreateDialog();

        Assert.True(dialog.HasNoBackups);
        Assert.Null(dialog.SelectedBackup);
        Assert.False(dialog.RestoreCommand.CanExecute(null));
    }

    [Fact]
    public void OpenBackupsFolder_OpensTheTargetsBackups()
    {
        var dialog = CreateDialog();

        dialog.OpenBackupsFolderCommand.Execute(null);

        _launcher.Received(1).OpenOrCreateDirectory(BackupDirectory);
    }

    [Fact]
    public void Rows_DescribeWhyEachBackupWasMade()
    {
        var dialog = CreateDialog(Backup(BackupReason.TrackReplacement, 5), Backup(BackupReason.Unknown, 1));

        Assert.Equal(Strings.backup_reason_track_replacement.CurrentValue, dialog.Backups[0].ReasonText);
        Assert.Equal(Strings.backup_reason_unknown.CurrentValue, dialog.Backups[1].ReasonText);
    }

    [Fact]
    public void Rows_NameAFewFilesButCountMany()
    {
        var few = Backup(BackupReason.RouteDetails, 5) with { Files = ["Networks/Tracks.bin", "RouteProperties.xml"] };
        var many = Backup(BackupReason.ScenarioSave, 1) with { Files = ["a", "b", "c"] };

        var dialog = CreateDialog(few, many);

        Assert.StartsWith("Networks/Tracks.bin, RouteProperties.xml", dialog.Backups[0].DetailsText);
        Assert.StartsWith(string.Format(Strings.backup_file_count.CurrentValue, 3), dialog.Backups[1].DetailsText);
    }

    private RestoreBackupViewModel CreateDialog(params BackupArchive[] backups)
    {
        var target = new BackupTarget
        {
            Name = "Riviera Express",
            BackupDirectory = BackupDirectory,
            Backups = backups,
        };

        return new RestoreBackupViewModel(target, _launcher);
    }

    private static BackupArchive Backup(BackupReason reason, int day)
    {
        return new BackupArchive
        {
            Path = $"backup-2026-12-0{day}_09-00-00-000000.zip",
            CreatedAt = new DateTimeOffset(2026, 12, day, 9, 0, 0, TimeSpan.Zero),
            Reason = reason,
            Files = ["Scenario.bin"],
            Size = 2048,
        };
    }
}
