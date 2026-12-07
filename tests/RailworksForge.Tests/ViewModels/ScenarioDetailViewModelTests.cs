using NSubstitute;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Backups;
using RailworksForge.Core.Consists;
using RailworksForge.Core.Content;
using RailworksForge.Core.ContentReports;
using RailworksForge.Core.Scenarios;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class ScenarioDetailViewModelTests
{
    private readonly Scenario _scenario = TestData.Scenario();
    private readonly IScenarioEditSession _session = Substitute.For<IScenarioEditSession>();
    private readonly IScenarioEditor _editor;
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly ILauncherService _launcher = Substitute.For<ILauncherService>();
    private readonly IScenarioService _scenarios = Substitute.For<IScenarioService>();
    private readonly ISavedConsistService _savedConsists = Substitute.For<ISavedConsistService>();
    private readonly IContentOriginService _origins = Fakes.ContentOrigins();
    private readonly Consist _express = TestData.Consist("1A01");
    private readonly Consist _freight = TestData.Consist("4M11");
    private readonly ScenarioDetailViewModel _page;

    public ScenarioDetailViewModelTests()
    {
        _editor = Fakes.Editor(_session, _scenario);
        _scenarios.CreateEditor(_scenario).Returns(_editor);
        _session.GetConsists(Arg.Any<CancellationToken>()).Returns([_express, _freight]);
        _origins.ForScenario(_scenario).Returns(ContentOrigin.FromWorkshop(3001));

        _page = new ScenarioDetailViewModel(
            _scenario,
            _navigation,
            _dialogs,
            _launcher,
            Substitute.For<IImageService>(),
            _scenarios,
            _savedConsists,
            _origins);
    }

    [Fact]
    public void ViewOnSteam_OpensTheScenariosOwnWorkshopPage()
    {
        _page.ViewOnSteamCommand.Execute(null);

        Assert.Equal(ContentSource.Workshop, _page.Origin.Source);
        _launcher.Received().OpenUri("steam://url/CommunityFilePage/3001");
    }

    [Fact]
    public void Editor_IsCreatedForThisScenario()
    {
        Assert.Same(_editor, _page.Editor);
    }

    [Fact]
    public async Task Activate_ListsTheScenarioServices()
    {
        await _page.Activate();

        Assert.Equal([_express, _freight], _page.Services.Select(service => service.Consist));
        _editor.Received(1).Update();
    }

    [Fact]
    public async Task SearchTerm_FiltersServices()
    {
        await _page.Activate();

        _page.SearchTerm = "4m11";

        Assert.Same(_freight, Assert.Single(_page.Services).Consist);
    }

    [Fact]
    public async Task SingleServiceCommands_NeedExactlyOneSelectedService()
    {
        await _page.Activate();

        Assert.False(_page.OpenServiceCommand.CanExecute(null));
        Assert.False(_page.SaveConsistCommand.CanExecute(null));

        SelectServices(0);

        Assert.True(_page.OpenServiceCommand.CanExecute(null));
        Assert.True(_page.SaveConsistCommand.CanExecute(null));

        SelectServices(0, 1);

        Assert.False(_page.OpenServiceCommand.CanExecute(null));
        Assert.False(_page.SaveConsistCommand.CanExecute(null));
    }

    [Fact]
    public async Task BulkCommands_NeedAtLeastOneSelectedService()
    {
        await _page.Activate();

        Assert.False(_page.ReplaceConsistCommand.CanExecute(null));
        Assert.False(_page.DeleteConsistCommand.CanExecute(null));

        SelectServices(0, 1);

        Assert.True(_page.ReplaceConsistCommand.CanExecute(null));
        Assert.True(_page.DeleteConsistCommand.CanExecute(null));
    }

    [Fact]
    public async Task OpenService_ShowsTheConsistWithTheSharedEditor()
    {
        await _page.Activate();
        SelectServices(1);

        _page.OpenServiceCommand.Execute(null);

        _navigation.Received(1).ShowConsist(_editor, _freight);
    }

    [Fact]
    public async Task DeleteConsist_Confirmed_DeletesEverySelectedConsist()
    {
        await _page.Activate();
        SelectServices(0, 1);
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(true);

        await _page.DeleteConsistCommand.ExecuteAsync(null);

        await _session.Received(1).DeleteConsists(Arg.Is<IEnumerable<Consist>>(targets => targets.SequenceEqual(new[] { _express, _freight })));
    }

    [Fact]
    public async Task DeleteConsist_Declined_DeletesNothing()
    {
        await _page.Activate();
        SelectServices(0);
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(false);

        await _page.DeleteConsistCommand.ExecuteAsync(null);

        await _session.DidNotReceiveWithAnyArgs().DeleteConsists(default!);
    }

    [Fact]
    public async Task DeleteConsist_AsksAboutEachConsistOrTheWholeSelection()
    {
        var questions = new List<ConfirmationDialogViewModel>();
        _dialogs.Show(Arg.Do<ConfirmationDialogViewModel>(questions.Add)).Returns(false);
        await _page.Activate();

        SelectServices(0);
        await _page.DeleteConsistCommand.ExecuteAsync(null);
        SelectServices(0, 1);
        await _page.DeleteConsistCommand.ExecuteAsync(null);

        Assert.Equal(Strings.delete_consist.CurrentValue, questions[0].AcceptLabel);
        Assert.Equal(Strings.delete_consists.CurrentValue, questions[1].AcceptLabel);
    }

    [Fact]
    public async Task DeleteConsist_IsUnavailableWhenTheSelectionHasThePlayersConsist()
    {
        var player = TestData.Consist("1S01", isPlayer: true);
        _session.GetConsists(Arg.Any<CancellationToken>()).Returns([_express, player]);
        await _page.Activate();

        SelectServices(0, 1);

        Assert.False(_page.DeleteConsistCommand.CanExecute(null));
        Assert.True(_page.ReplaceConsistCommand.CanExecute(null));

        SelectServices(0);

        Assert.True(_page.DeleteConsistCommand.CanExecute(null));
    }

    [Fact]
    public async Task DeleteConsist_WarnsAboutVehiclesThatInstructionsTarget()
    {
        ConfirmationDialogViewModel? shown = null;
        _dialogs.Show(Arg.Do<ConfirmationDialogViewModel>(dialog => shown = dialog)).Returns(false);
        _session.GetTargetsOrphanedByDeleting(Arg.Any<IEnumerable<Consist>>()).Returns(["W1", "W2"]);
        await _page.Activate();
        SelectServices(1);

        await _page.DeleteConsistCommand.ExecuteAsync(null);

        var warning = string.Format(Strings.orphaned_targets_warning.CurrentValue, "W1, W2");

        Assert.Contains(warning, shown?.BodyText);
        await _session.DidNotReceiveWithAnyArgs().DeleteConsists(default!);
    }

    [Fact]
    public async Task DeleteConsist_WithoutTargetedVehicles_AsksWithoutAWarning()
    {
        ConfirmationDialogViewModel? shown = null;
        _dialogs.Show(Arg.Do<ConfirmationDialogViewModel>(dialog => shown = dialog)).Returns(true);
        _session.GetTargetsOrphanedByDeleting(Arg.Any<IEnumerable<Consist>>()).Returns([]);
        await _page.Activate();
        SelectServices(1);

        await _page.DeleteConsistCommand.ExecuteAsync(null);

        var summary = string.Format(Strings.consist_summary.CurrentValue, _freight.ServiceName, _freight.LocomotiveName);

        Assert.Equal($"{Strings.confirm_delete_consist.CurrentValue}\n\n{summary}", shown?.BodyText);
        await _session.Received(1).DeleteConsists(Arg.Any<IEnumerable<Consist>>());
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task ReplaceConsist_ThatRemovesTargetedVehicles_IsOnlyMadeOnceConfirmed(
        bool confirmed,
        int replacements)
    {
        var replacement = TestData.PreloadConsist();
        var dialog = CreateReplaceConsistDialog();
        _dialogs.Create<ReplaceConsistViewModel>().Returns(dialog);
        _dialogs.Show(dialog).Returns(replacement);
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(confirmed);
        _session
            .GetTargetsOrphanedByReplacing(Arg.Any<IEnumerable<Consist>>(), replacement.ConsistEntries.Count)
            .Returns(["W1"]);
        await _page.Activate();
        SelectServices(1);

        await _page.ReplaceConsistCommand.ExecuteAsync(null);

        await _dialogs.Received(1).Show(Arg.Is<ConfirmationDialogViewModel>(shown =>
            shown.Title == Strings.orphaned_targets_title.CurrentValue));
        await _session.Received(replacements).ReplaceConsists(Arg.Any<IEnumerable<Consist>>(), replacement);
    }

    [Fact]
    public async Task ReplaceConsist_ThatKeepsEveryTargetedVehicle_AsksNothingMore()
    {
        var replacement = TestData.PreloadConsist();
        var dialog = CreateReplaceConsistDialog();
        _dialogs.Create<ReplaceConsistViewModel>().Returns(dialog);
        _dialogs.Show(dialog).Returns(replacement);
        _session.GetTargetsOrphanedByReplacing(Arg.Any<IEnumerable<Consist>>(), Arg.Any<int>()).Returns([]);
        await _page.Activate();
        SelectServices(1);

        await _page.ReplaceConsistCommand.ExecuteAsync(null);

        await _dialogs.DidNotReceiveWithAnyArgs().Show(default(ConfirmationDialogViewModel)!);
        await _session.Received(1).ReplaceConsists(Arg.Any<IEnumerable<Consist>>(), replacement);
    }

    [Fact]
    public async Task ReplaceConsist_ReplacesTheSelectionWithTheChosenConsist()
    {
        var replacement = TestData.PreloadConsist();
        var dialog = CreateReplaceConsistDialog();
        _dialogs.Create<ReplaceConsistViewModel>().Returns(dialog);
        _dialogs.Show(dialog).Returns(replacement);
        await _page.Activate();
        SelectServices(1);

        await _page.ReplaceConsistCommand.ExecuteAsync(null);

        await _session.Received(1).ReplaceConsists(Arg.Is<IEnumerable<Consist>>(targets => targets.Single() == _freight), replacement);
    }

    [Fact]
    public async Task ReplaceWithPreset_ReplacesTheSelectionWithThePresetsTrain()
    {
        var preset = TestData.PreloadConsist("Riviera Express");
        var dialog = new ApplyPresetViewModel(_savedConsists, _dialogs);
        _dialogs.Create<ApplyPresetViewModel>().Returns(dialog);
        _dialogs.Show(dialog).Returns(preset);
        await _page.Activate();
        SelectServices(0, 1);

        await _page.ReplaceWithPresetCommand.ExecuteAsync(null);

        await _session.Received(1).ReplaceConsists(
            Arg.Is<IEnumerable<Consist>>(targets => targets.Count() == 2),
            preset);
    }

    [Fact]
    public async Task ReplaceWithPreset_CancelledDialog_ReplacesNothing()
    {
        var dialog = new ApplyPresetViewModel(_savedConsists, _dialogs);
        _dialogs.Create<ApplyPresetViewModel>().Returns(dialog);
        _dialogs.Show(dialog).Returns((PreloadConsist?)null);
        await _page.Activate();
        SelectServices(0);

        await _page.ReplaceWithPresetCommand.ExecuteAsync(null);

        await _session.DidNotReceiveWithAnyArgs().ReplaceConsists(default!, default!);
    }

    [Fact]
    public async Task ReplaceConsist_CancelledDialog_ReplacesNothing()
    {
        var dialog = CreateReplaceConsistDialog();
        _dialogs.Create<ReplaceConsistViewModel>().Returns(dialog);
        _dialogs.Show(dialog).Returns((PreloadConsist?)null);
        await _page.Activate();
        SelectServices(1);

        await _page.ReplaceConsistCommand.ExecuteAsync(null);

        await _session.DidNotReceiveWithAnyArgs().ReplaceConsists(default!, default!);
    }

    [Fact]
    public async Task EditDetails_BuffersTheEditedDetailsInTheSession()
    {
        var details = TestData.ScenarioDetails();
        var edited = details with { DurationMinutes = 95 };
        _session.GetDetails().Returns(details);
        _dialogs.Show(Arg.Any<EditScenarioDetailsViewModel>()).Returns(edited);
        await _page.Activate();

        await _page.EditDetailsCommand.ExecuteAsync(null);

        await _session.Received(1).UpdateDetails(edited);
        _navigation.Received().UpdateCurrentScenario(_scenario);
    }

    [Fact]
    public async Task EditDetails_ShowsTheRenamedScenarioInTheHeader()
    {
        var details = TestData.ScenarioDetails();
        var renamed = _scenario with { Name = "1A01 Euston - Glasgow (Sundays)" };
        _session.GetDetails().Returns(details);
        _dialogs.Show(Arg.Any<EditScenarioDetailsViewModel>()).Returns(details with { DurationMinutes = 95 });
        await _page.Activate();
        _editor.Scenario.Returns(renamed);

        await _page.EditDetailsCommand.ExecuteAsync(null);

        Assert.Same(renamed, _page.Scenario);
        _navigation.Received().UpdateCurrentScenario(renamed);
    }

    [Fact]
    public async Task EditDetails_ShowsTheDlcNoticeForADlcScenario()
    {
        var origin = ContentOrigin.FromDlc(new SteamAddOn(65255, "Settle to Carlisle"));
        var dialogs = new List<EditScenarioDetailsViewModel>();
        _origins.ForScenario(_scenario).Returns(origin);
        _session.GetDetails().Returns(TestData.ScenarioDetails());
        _dialogs.Show(Arg.Do<EditScenarioDetailsViewModel>(dialogs.Add)).Returns((ScenarioDetails?)null);
        var page = new ScenarioDetailViewModel(
            _scenario,
            _navigation,
            _dialogs,
            _launcher,
            Substitute.For<IImageService>(),
            _scenarios,
            _savedConsists,
            _origins);
        await page.Activate();

        await page.EditDetailsCommand.ExecuteAsync(null);

        Assert.True(Assert.Single(dialogs).IsDlc);
    }

    [Fact]
    public async Task EditDetails_CancelledDialog_ChangesNothing()
    {
        _session.GetDetails().Returns(TestData.ScenarioDetails());
        _dialogs.Show(Arg.Any<EditScenarioDetailsViewModel>()).Returns((ScenarioDetails?)null);
        await _page.Activate();

        await _page.EditDetailsCommand.ExecuteAsync(null);

        await _session.DidNotReceiveWithAnyArgs().UpdateDetails(default!);
    }

    [Fact]
    public async Task PendingChanges_DescribeAnEditedDetailsChange()
    {
        await _page.Activate();
        var change = new ScenarioChange(ScenarioChangeKind.EditDetails, string.Empty, 1);
        _editor.PendingChanges.Returns([change]);

        Fakes.SetPendingChanges(_editor, true);

        Assert.Contains(Strings.change_edited_details.CurrentValue, _page.PendingChanges.Details);
    }

    [Fact]
    public async Task SaveConsist_SavesUnderTheChosenName()
    {
        _dialogs.Show(Arg.Any<SaveConsistViewModel>()).Returns("My Pendolino");
        await _page.Activate();
        SelectServices(0);

        await _page.SaveConsistCommand.ExecuteAsync(null);

        await _savedConsists.Received(1).Save(_editor, _express, "My Pendolino", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SaveConsist_SuggestsTheLocomotiveName()
    {
        SaveConsistViewModel? shown = null;
        _dialogs.Show(Arg.Do<SaveConsistViewModel>(dialog => shown = dialog)).Returns((string?)null);
        await _page.Activate();
        SelectServices(0);

        await _page.SaveConsistCommand.ExecuteAsync(null);

        Assert.Equal(_express.LocomotiveName, shown?.Name);
        await _savedConsists.DidNotReceiveWithAnyArgs().Save(default!, default!, default!, default);
    }

    [Fact]
    public void EditCommands_FollowTheEditorsPendingChanges()
    {
        Assert.False(_page.ApplyChangesCommand.CanExecute(null));
        Assert.False(_page.DiscardChangesCommand.CanExecute(null));

        Fakes.SetPendingChanges(_editor, true);

        Assert.True(_page.ApplyChangesCommand.CanExecute(null));
        Assert.True(_page.DiscardChangesCommand.CanExecute(null));
    }

    [Fact]
    public async Task RestoreBackup_RestoresTheChosenBackupAndReloadsTheServices()
    {
        var backup = Backup();
        var dialog = CreateRestoreBackupDialog(backup);
        _scenarios.GetBackups(_scenario).Returns([backup]);
        _dialogs.Create<RestoreBackupViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns(backup);
        await _page.Activate();

        await _page.RestoreBackupCommand.ExecuteAsync(null);

        await _scenarios.Received(1).RestoreBackup(_scenario, backup, Arg.Any<CancellationToken>());
        _editor.Received(1).Discard();
        _editor.Received(2).Update();
    }

    [Fact]
    public async Task RestoreBackup_CancelledDialog_RestoresNothing()
    {
        var dialog = CreateRestoreBackupDialog(Backup());
        _dialogs.Create<RestoreBackupViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns((BackupArchive?)null);

        await _page.RestoreBackupCommand.ExecuteAsync(null);

        await _scenarios.DidNotReceiveWithAnyArgs().RestoreBackup(default!, default!, default);
        _editor.DidNotReceive().Discard();
    }

    [Fact]
    public async Task RestoreBackup_Failed_KeepsTheLoadedServicesAndShowsTheError()
    {
        var backup = Backup();
        var dialog = CreateRestoreBackupDialog(backup);
        _dialogs.Create<RestoreBackupViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns(backup);
        var failure = Task.FromException(new IOException("locked"));

        _scenarios.RestoreBackup(_scenario, backup, Arg.Any<CancellationToken>()).Returns(failure);
        await _page.Activate();

        await _page.RestoreBackupCommand.ExecuteAsync(null);

        Assert.True(_page.Loading.HasError);
        _editor.DidNotReceive().Discard();
    }

    [Fact]
    public void RestoreBackup_IsUnavailableWhileThereAreUnsavedChanges()
    {
        Assert.True(_page.RestoreBackupCommand.CanExecute(null));

        Fakes.SetPendingChanges(_editor, true);

        Assert.False(_page.RestoreBackupCommand.CanExecute(null));
    }

    [Fact]
    public async Task DuplicateScenario_OpensTheCopy()
    {
        var copy = _scenario with { Id = "copy-id", Name = "Copy" };
        _dialogs.Show(Arg.Any<DuplicateScenarioViewModel>()).Returns("Copy");
        _scenarios.Duplicate(_scenario, "Copy", Arg.Any<CancellationToken>()).Returns(copy);

        await _page.DuplicateScenarioCommand.ExecuteAsync(null);

        _navigation.Received(1).ShowScenario(copy);
    }

    [Fact]
    public async Task DuplicateScenario_Dismissed_CopiesNothing()
    {
        _dialogs.Show(Arg.Any<DuplicateScenarioViewModel>()).Returns((string?)null);

        await _page.DuplicateScenarioCommand.ExecuteAsync(null);

        await _scenarios.DidNotReceiveWithAnyArgs().Duplicate(default!, default!, default);
        _navigation.DidNotReceiveWithAnyArgs().ShowScenario(default!);
    }

    [Fact]
    public void DuplicateScenario_IsUnavailableWhileThereAreUnsavedChanges()
    {
        Assert.True(_page.DuplicateScenarioCommand.CanExecute(null));

        Fakes.SetPendingChanges(_editor, true);

        Assert.False(_page.DuplicateScenarioCommand.CanExecute(null));
    }

    private static BackupArchive Backup()
    {
        return new BackupArchive
        {
            Path = "backup-2026-12-05_09-12-44-1a2b3c.zip",
            CreatedAt = new DateTimeOffset(2026, 12, 5, 9, 12, 44, TimeSpan.Zero),
            Reason = BackupReason.ScenarioSave,
            Files = ["Scenario.bin"],
            Size = 2048,
        };
    }

    private RestoreBackupViewModel CreateRestoreBackupDialog(BackupArchive backup)
    {
        var target = new BackupTarget
        {
            Name = _scenario.Name,
            BackupDirectory = _scenario.BackupDirectory,
            Backups = [backup],
        };

        return new RestoreBackupViewModel(target, _launcher);
    }

    [Fact]
    public async Task ApplyChanges_WhenTheScenarioChangedOnDisk_ShowsWhyNothingWasSaved()
    {
        Fakes.SetPendingChanges(_editor, true);
        _editor.Apply(Arg.Any<CancellationToken>()).Returns(false);

        await _page.ApplyChangesCommand.ExecuteAsync(null);

        Assert.Equal(Strings.scenario_changed_on_disk.CurrentValue, _page.Loading.ErrorMessage);
        Assert.False(_page.Loading.CanRetry);
    }

    [Fact]
    public async Task ApplyChanges_Saved_ShowsNoError()
    {
        Fakes.SetPendingChanges(_editor, true);
        _editor.Apply(Arg.Any<CancellationToken>()).Returns(true);

        await _page.ApplyChangesCommand.ExecuteAsync(null);

        Assert.False(_page.Loading.HasError);
        _editor.Received(1).Update();
    }

    [Fact]
    public async Task DiscardChanges_DiscardsAndReloadsTheServices()
    {
        Fakes.SetPendingChanges(_editor, true);

        await _page.DiscardChangesCommand.ExecuteAsync(null);

        _editor.Received(1).Discard();
        Assert.Equal(2, _page.Services.Count);
    }

    [Fact]
    public async Task ExportBinToXml_OpensTheExportedFilesFolder()
    {
        var exportDirectory = Path.Join(Path.GetTempPath(), "exports", "scenario");
        _scenarios.ExportBinToXml(_scenario).Returns(Path.Join(exportDirectory, "Scenario.bin.xml"));

        await _page.ExportBinToXmlCommand.ExecuteAsync(null);

        _launcher.Received(1).OpenDirectory(exportDirectory);
    }

    [Fact]
    public async Task ScenarioFileCommands_ActOnThisScenario()
    {
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(true);

        await _page.ConvertXmlToBinCommand.ExecuteAsync(null);
        await _page.ExtractScenariosCommand.ExecuteAsync(null);
        _page.OpenInExplorerCommand.Execute(null);
        _page.OpenBackupsFolderCommand.Execute(null);

        await _scenarios.Received(1).ConvertXmlToBin(_scenario);
        _scenarios.Received(1).ExtractScenarios(_scenario.Route);
        _launcher.Received(1).OpenDirectory(_scenario.BrowsableDirectoryPath);
        _launcher.Received(1).OpenOrCreateDirectory(_scenario.BackupDirectory);
    }

    [Fact]
    public async Task ConvertXmlToBin_Declined_ConvertsNothing()
    {
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(false);

        await _page.ConvertXmlToBinCommand.ExecuteAsync(null);

        await _scenarios.DidNotReceiveWithAnyArgs().ConvertXmlToBin(default!);
    }

    [Fact]
    public async Task ConvertXmlToBin_Confirmed_ListsTheConvertedScenariosServices()
    {
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(true);
        _scenarios.ConvertXmlToBin(_scenario).Returns("Scenario.bin");

        await _page.ConvertXmlToBinCommand.ExecuteAsync(null);

        _editor.Received(1).Discard();
        Assert.Equal(2, _page.Services.Count);
    }

    [Fact]
    public async Task ConvertXmlToBin_Failed_KeepsTheEditorsSession()
    {
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(true);
        _scenarios.ConvertXmlToBin(_scenario).Returns(Task.FromException<string>(new IOException("serz failed")));

        await _page.ConvertXmlToBinCommand.ExecuteAsync(null);

        _editor.DidNotReceive().Discard();
        Assert.True(_page.Loading.HasError);
    }

    [Fact]
    public void ConvertXmlToBin_WithUnsavedChanges_IsUnavailable()
    {
        Fakes.SetPendingChanges(_editor, true);

        Assert.False(_page.ConvertXmlToBinCommand.CanExecute(null));
    }

    private void SelectServices(params int[] indexes)
    {
        _page.SelectedServices.Clear();

        foreach (var index in indexes)
        {
            _page.SelectedServices.Add(_page.Services[index]);
        }
    }

    private static ReplaceConsistViewModel CreateReplaceConsistDialog()
    {
        return new ReplaceConsistViewModel(
            Substitute.For<IAssetDirectoryTreeService>(),
            Substitute.For<IPreloadConsistService>(),
            Substitute.For<IImageService>(),
            Substitute.For<ILauncherService>());
    }

    [Fact]
    public async Task Selection_IsCountedAndCanBeCleared()
    {
        await _page.Activate();

        _page.SelectedServices.Add(_page.Services[0]);
        _page.SelectedServices.Add(_page.Services[1]);

        Assert.Equal(2, _page.SelectedCount);
        Assert.Equal(string.Format(Strings.items_selected.CurrentValue, 2), _page.SelectionText);

        _page.ClearSelectionCommand.Execute(null);

        Assert.Equal(0, _page.SelectedCount);
    }

    [Fact]
    public async Task PendingChanges_DescribeTheEditorsChanges()
    {
        await _page.Activate();
        var change = new ScenarioChange(ScenarioChangeKind.DeleteConsists, "4M11", 1);
        _editor.PendingChanges.Returns([change]);

        Fakes.SetPendingChanges(_editor, true);

        Assert.True(_page.PendingChanges.HasChanges);
        Assert.Equal(Strings.unsaved_change_one.CurrentValue, _page.PendingChanges.Summary);
        Assert.Contains(string.Format(Strings.change_deleted_consist.CurrentValue, "4M11"), _page.PendingChanges.Details);
    }

    [Fact]
    public void ExportContentReport_IsUnavailableWhileThereAreUnsavedChanges()
    {
        Assert.True(_page.ExportContentReportCommand.CanExecute(null));

        Fakes.SetPendingChanges(_editor, true);

        Assert.False(_page.ExportContentReportCommand.CanExecute(null));
    }

    [Fact]
    public async Task ExportContentReport_OpensTheReportForThisScenario()
    {
        ContentReportTarget? target = null;
        _dialogs
            .Create<ExportContentReportViewModel>(Arg.Any<object[]>())
            .Returns(call =>
            {
                target = (ContentReportTarget)call.Arg<object[]>()[0];

                return new ExportContentReportViewModel(
                    target,
                    Substitute.For<IContentReportService>(),
                    Substitute.For<IClipboardService>(),
                    Substitute.For<IStoragePickerService>());
            });

        await _page.ExportContentReportCommand.ExecuteAsync(null);

        Assert.Equal(new ContentReportTarget(_scenario.Route, _scenario), target);
        await _dialogs.Received(1).Show(Arg.Any<ExportContentReportViewModel>());
    }
}
