using System.Linq;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Packaging;
using RailworksForge.Translations;
using RailworksForge.Util;

namespace RailworksForge.ViewModels;

public partial class UninstallPackageViewModel(IPackageInstallService packages) : DialogViewModel<InstalledPackage>
{
    public SearchableCollection<InstalledPackageViewModel> Packages { get; } = new(package => package.SearchIndex);

    public bool HasNoPackages => Packages.Source.Count is 0 && Loading.IsIdle;

    [ObservableProperty]
    public partial string? SearchTerm { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UninstallCommand))]
    public partial InstalledPackageViewModel? SelectedPackage { get; set; }

    private bool HasSelectedPackage => SelectedPackage is not null;

    protected override Task OnActivated()
    {
        return Loading.RunAsync(
            Strings.loading_installed_packages.CurrentValue,
            _ => Task.Run(packages.GetInstalledPackages),
            installed =>
            {
                Packages.Reset(installed.Select(package => new InstalledPackageViewModel(package)));
                Packages.Filter(SearchTerm);
                OnPropertyChanged(nameof(HasNoPackages));
            });
    }

    partial void OnSearchTermChanged(string? value)
    {
        Packages.Filter(value);
    }

    [RelayCommand(CanExecute = nameof(HasSelectedPackage))]
    private void Uninstall()
    {
        Close(SelectedPackage!.Package);
    }
}
