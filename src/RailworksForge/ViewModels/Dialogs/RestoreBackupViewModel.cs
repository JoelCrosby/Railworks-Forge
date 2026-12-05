using System.Collections.Generic;
using System.Linq;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Backups;
using RailworksForge.Services;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public partial class RestoreBackupViewModel : DialogViewModel<BackupArchive>
{
    private readonly ILauncherService _launcher;
    private readonly string _backupDirectory;

    public RestoreBackupViewModel(BackupTarget target, ILauncherService launcher)
    {
        _launcher = launcher;
        _backupDirectory = target.BackupDirectory;
        HintText = string.Format(Strings.restore_backup_hint.CurrentValue, target.Name);
        Backups = target.Backups.Select(backup => new BackupItemViewModel(backup)).ToList();
        SelectedBackup = Backups.FirstOrDefault();
    }

    public string HintText { get; }

    public IReadOnlyList<BackupItemViewModel> Backups { get; }

    public bool HasBackups => Backups.Count > 0;

    public bool HasNoBackups => !HasBackups;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    public partial BackupItemViewModel? SelectedBackup { get; set; }

    private bool HasSelectedBackup => SelectedBackup is not null;

    [RelayCommand(CanExecute = nameof(HasSelectedBackup))]
    private void Restore()
    {
        Close(SelectedBackup!.Backup);
    }

    [RelayCommand]
    private void OpenBackupsFolder()
    {
        _launcher.OpenOrCreateDirectory(_backupDirectory);
    }
}
