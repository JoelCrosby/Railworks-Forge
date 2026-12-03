using System;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Services;
using RailworksForge.Translations;

using Serilog;

namespace RailworksForge.ViewModels;

public partial class UpdateViewModel : ObservableObject
{
    private readonly IUpdateService _updates;
    private readonly IAppLifetimeService _lifetime;
    private readonly INavigationService _navigation;
    private readonly IBackgroundWork _work;
    private readonly IDialogService _dialogs;

    public UpdateViewModel(
        IUpdateService updates,
        IAppLifetimeService lifetime,
        INavigationService navigation,
        IBackgroundWork work,
        IDialogService dialogs)
    {
        _updates = updates;
        _lifetime = lifetime;
        _navigation = navigation;
        _work = work;
        _dialogs = dialogs;

        work.Changed += RestartCommand.NotifyCanExecuteChanged;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReady))]
    public partial string? Version { get; set; }

    public bool IsReady => Version is not null;

    [ObservableProperty]
    public partial bool IsBlockedByAnotherCopy { get; set; }

    // Closing part-way through a save or conversion would leave the game's files incomplete.
    private bool CanRestart => !_work.IsRunning;

    // Being offline is normal, so a failed check is only logged and tried again at the next start.
    public async Task Check()
    {
        try
        {
            Version = await Task.Run(_updates.DownloadLatest);
        }
        catch (Exception exception)
        {
            Log.Warning(exception, "Could not check for updates");
        }
    }

    [RelayCommand(CanExecute = nameof(CanRestart))]
    private async Task Restart()
    {
        IsBlockedByAnotherCopy = _updates.IsAnotherCopyRunning;

        if (IsBlockedByAnotherCopy)
        {
            return;
        }

        var hasUnsavedChanges = _navigation.CurrentEditor is { HasPendingChanges: true };
        var canDiscardChanges = !hasUnsavedChanges || await ConfirmDiscard();

        if (!canDiscardChanges)
        {
            return;
        }

        _updates.InstallAfterExit();
        _lifetime.Shutdown();
    }

    [RelayCommand]
    private void Dismiss()
    {
        Version = null;
    }

    private Task<bool> ConfirmDiscard()
    {
        var confirmation = new ConfirmationDialogViewModel
        {
            Title = Strings.scenario_unsaved_changes.CurrentValue,
            BodyText = Strings.scenario_unsaved_changes_body.CurrentValue,
            AcceptLabel = Strings.discard_changes.CurrentValue,
        };

        return _dialogs.Show(confirmation);
    }
}
