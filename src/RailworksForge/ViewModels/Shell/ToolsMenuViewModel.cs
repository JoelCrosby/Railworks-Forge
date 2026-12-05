using System;
using System.IO;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Packaging;
using RailworksForge.Core.Serialization;
using RailworksForge.Services;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public partial class ToolsMenuViewModel(
    ToolsActivity tools,
    IStoragePickerService picker,
    ISerzFileService serz,
    IPackageInstallService packages,
    IDialogService dialogs) : ObservableObject
{
    private static FileTypeFilter BinaryFiles => new(Strings.serz_binary_files.CurrentValue, ["*.bin"]);

    private static FileTypeFilter XmlFiles => new(Strings.serz_xml_files.CurrentValue, ["*.xml"]);

    private static FileTypeFilter PackageFiles => new(Strings.packages.CurrentValue, ["*.rwp", "*.rpk"]);

    public LoadingOperation Operations => tools.Loading;

    [RelayCommand]
    private async Task ConvertBinToXml()
    {
        var path = await picker.PickFile(Strings.select_bin_file.CurrentValue, BinaryFiles);
        var isBinary = path is not null && Path.GetExtension(path) is ".bin";

        if (!isBinary || Operations.IsLoading)
        {
            return;
        }

        await Operations.RunAsync(Strings.converting_file.CurrentValue, token => serz.ConvertBinToXml(path!, token));
    }

    [RelayCommand]
    private async Task ConvertXmlToBin()
    {
        var path = await picker.PickFile(Strings.select_xml_file.CurrentValue, XmlFiles);
        var isXml = path is not null && Path.GetExtension(path) is ".xml";

        if (!isXml || Operations.IsLoading)
        {
            return;
        }

        await Operations.RunAsync(Strings.converting_file.CurrentValue, token => serz.ConvertXmlToBin(path!, token));
    }

    [RelayCommand]
    private async Task InstallPackage()
    {
        var files = await picker.PickFiles(Strings.select_package_files.CurrentValue, PackageFiles);

        if (files.Count is 0 || Operations.IsLoading)
        {
            return;
        }

        var previews = await Operations.LoadAsync(
            Strings.reading_packages.CurrentValue,
            token => packages.Preview(files, token));

        if (previews is null)
        {
            return;
        }

        var dialog = new InstallPackagesViewModel(previews);
        var choice = await dialogs.Show(dialog);

        if (choice is null)
        {
            return;
        }

        var progress = new Progress<InstallProgress>(tools.Progress.UpdateProgress);

        try
        {
            await Operations.RunAsync(
                Strings.installing_packages.CurrentValue,
                _ => packages.Install(files, choice.BackUpReplacedFiles, progress));
        }
        finally
        {
            tools.Progress.ClearProgress();
        }
    }

    [RelayCommand]
    private async Task UninstallPackage()
    {
        if (Operations.IsLoading)
        {
            return;
        }

        var dialog = dialogs.Create<UninstallPackageViewModel>();
        var package = await dialogs.Show(dialog);

        if (package is null)
        {
            return;
        }

        var isConfirmed = await ConfirmUninstall(package);

        if (!isConfirmed)
        {
            return;
        }

        var progress = new Progress<InstallProgress>(tools.Progress.UpdateProgress);

        try
        {
            await Operations.RunAsync(
                Strings.uninstalling_packages.CurrentValue,
                token => packages.Uninstall(package, progress, token));
        }
        finally
        {
            tools.Progress.ClearProgress();
        }
    }

    private Task<bool> ConfirmUninstall(InstalledPackage package)
    {
        var deletion = string.Format(Strings.confirm_uninstall_package.CurrentValue, package.Name, package.Files.Count);
        var restoration = package.HasInstallBackup
            ? Strings.uninstall_restores_replaced_files.CurrentValue
            : Strings.uninstall_without_backup.CurrentValue;

        var confirmation = new ConfirmationDialogViewModel
        {
            Title = Strings.uninstall_package.CurrentValue,
            BodyText = $"{deletion}\n\n{restoration}",
            AcceptLabel = Strings.uninstall.CurrentValue,
        };

        return dialogs.Show(confirmation);
    }
}
