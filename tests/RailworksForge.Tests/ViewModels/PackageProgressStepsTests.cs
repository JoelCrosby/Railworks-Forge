using RailworksForge.Core.Packaging;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class PackageProgressStepsTests
{
    private readonly ProgressStepsViewModel _progress = new();

    [Fact]
    public void Installing_ListsTheStagesUnderThePackageName()
    {
        var steps = new PackageProgressSteps(_progress, backUpReplacedFiles: true);

        steps.Show(Stage(InstallStage.Installing));

        Assert.Equal(4, _progress.Steps.Count);
        Assert.Equal(string.Format(Strings.installing_package.CurrentValue, "WCML"), _progress.Heading);
        Assert.True(_progress.Steps[0].IsActive);
    }

    [Fact]
    public void Installing_WithoutBackup_LeavesOutTheBackupStep()
    {
        var steps = new PackageProgressSteps(_progress, backUpReplacedFiles: false);

        steps.Show(Stage(InstallStage.Installing));

        Assert.Equal(3, _progress.Steps.Count);
        Assert.DoesNotContain(_progress.Steps, step => step.Title == Strings.install_step_backup.CurrentValue);
    }

    [Fact]
    public void FileProgress_ShowsTheFilesStepWithItsCount()
    {
        var steps = new PackageProgressSteps(_progress, backUpReplacedFiles: false);

        steps.Show(Stage(InstallStage.Installing));
        steps.Show(Stage(InstallStage.ClearingCache) with { FilesProcessed = 4, FileCount = 10, Progress = 40 });

        var files = _progress.Steps[2];
        Assert.True(files.IsActive);
        Assert.True(_progress.Steps[1].IsDone);
        Assert.Equal(string.Format(Strings.step_files.CurrentValue, 4, 10), files.Detail);
        Assert.Equal(40, _progress.Percentage);
    }

    [Fact]
    public void Installed_CompletesEveryStep()
    {
        var steps = new PackageProgressSteps(_progress, backUpReplacedFiles: false);

        steps.Show(Stage(InstallStage.Installing));
        steps.Show(Stage(InstallStage.Installed) with { IsLoading = false });

        Assert.All(_progress.Steps, step => Assert.True(step.IsDone));
        Assert.Equal(string.Format(Strings.package_installed.CurrentValue, "WCML"), _progress.Heading);
    }

    [Fact]
    public void Uninstalled_ShowsWhatWasDeletedAndPutBack()
    {
        var steps = new PackageProgressSteps(_progress, backUpReplacedFiles: false);

        steps.Show(Stage(InstallStage.Uninstalling));
        steps.Show(Stage(InstallStage.Uninstalled) with
        {
            IsLoading = false,
            UninstallResult = new UninstallResult { DeletedFiles = 12, RestoredFiles = 3, SharedFiles = 1 },
        });

        var step = Assert.Single(_progress.Steps);
        Assert.True(step.IsDone);
        Assert.Equal(string.Format(Strings.uninstall_result.CurrentValue, 12, 3, 1), step.Detail);
        Assert.Equal(string.Format(Strings.package_uninstalled.CurrentValue, "WCML"), _progress.Heading);
    }

    private static InstallProgress Stage(InstallStage stage)
    {
        return new InstallProgress { Stage = stage, PackageName = "WCML", Progress = 0, IsLoading = true };
    }
}
