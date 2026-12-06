using System.Collections.Generic;

using RailworksForge.Core.Packaging;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

// Lists the stages of a package install or uninstall as steps, from the progress the packager reports. Each package
// in a batch starts its own list, headed with its name.
public class PackageProgressSteps(ProgressStepsViewModel steps, bool backUpReplacedFiles)
{
    private const int BackupStep = 1;

    private int CacheStep => backUpReplacedFiles ? 2 : 1;

    private int FilesStep => CacheStep + 1;

    public void Show(InstallProgress progress)
    {
        var name = progress.PackageName;

        switch (progress.Stage)
        {
            case InstallStage.Installing:
                steps.Reset(GetInstallTitles());
                steps.Heading = string.Format(Strings.installing_package.CurrentValue, name);
                steps.Show(0, 0, 0, string.Empty);
                break;

            case InstallStage.AlreadyInstalled:
                steps.Heading = string.Format(Strings.package_already_installed.CurrentValue, name);
                steps.Complete();
                break;

            case InstallStage.Scanning:
                steps.Show(0, 0, 0, string.Empty);
                break;

            case InstallStage.BackingUp:
                steps.Show(BackupStep, 0, 0, string.Empty);
                break;

            // The packager stays at this stage while it writes, reporting a file count once writing starts.
            case InstallStage.ClearingCache when progress.FileCount > 0:
                var detail = string.Format(Strings.step_files.CurrentValue, progress.FilesProcessed, progress.FileCount);

                steps.Show(FilesStep, progress.FilesProcessed, progress.FileCount, detail);
                break;

            case InstallStage.ClearingCache:
                steps.Show(CacheStep, 0, 0, string.Empty);
                break;

            case InstallStage.Installed:
                steps.Heading = string.Format(Strings.package_installed.CurrentValue, name);
                steps.Complete();
                break;

            case InstallStage.Uninstalling:
                steps.Reset([Strings.uninstall_step_files.CurrentValue]);
                steps.Heading = string.Format(Strings.uninstalling_package.CurrentValue, name);
                steps.Show(0, 0, 0, string.Empty);
                break;

            case InstallStage.Uninstalled:
                steps.Heading = string.Format(Strings.package_uninstalled.CurrentValue, name);
                steps.Complete();
                ShowUninstallResult(progress.UninstallResult);
                break;
        }
    }

    private List<string> GetInstallTitles()
    {
        List<string> titles = [Strings.install_step_scan.CurrentValue];

        if (backUpReplacedFiles)
        {
            titles.Add(Strings.install_step_backup.CurrentValue);
        }

        titles.Add(Strings.install_step_cache.CurrentValue);
        titles.Add(Strings.install_step_files.CurrentValue);

        return titles;
    }

    private void ShowUninstallResult(UninstallResult? result)
    {
        if (result is null || steps.Steps.Count is 0)
        {
            return;
        }

        steps.Steps[0].Detail = string.Format(
            Strings.uninstall_result.CurrentValue,
            result.DeletedFiles,
            result.RestoredFiles,
            result.SharedFiles);
    }
}
