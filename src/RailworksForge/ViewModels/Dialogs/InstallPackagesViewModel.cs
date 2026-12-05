using System.Collections.Generic;
using System.Linq;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Packaging;

namespace RailworksForge.ViewModels;

public sealed record InstallPackagesChoice(bool BackUpReplacedFiles);

public partial class InstallPackagesViewModel : DialogViewModel<InstallPackagesChoice>
{
    public InstallPackagesViewModel(IReadOnlyList<PackagePreview> previews)
    {
        Packages = previews.Select(preview => new PackagePreviewViewModel(preview)).ToList();
    }

    public IReadOnlyList<PackagePreviewViewModel> Packages { get; }

    public bool ReplacesFiles => Packages.Any(package => package.ReplacesFiles);

    private bool CanInstall => Packages.Any(package => !package.IsAlreadyInstalled);

    [ObservableProperty]
    public partial bool BackUpReplacedFiles { get; set; } = true;

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private void Install()
    {
        Close(new InstallPackagesChoice(BackUpReplacedFiles));
    }
}
