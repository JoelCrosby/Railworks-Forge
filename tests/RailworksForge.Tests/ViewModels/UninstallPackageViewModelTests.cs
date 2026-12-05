using NSubstitute;

using RailworksForge.Core.Packaging;
using RailworksForge.Tests.Support;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class UninstallPackageViewModelTests
{
    private readonly IPackageInstallService _packages = Substitute.For<IPackageInstallService>();
    private readonly UninstallPackageViewModel _dialog;

    public UninstallPackageViewModelTests()
    {
        _dialog = new UninstallPackageViewModel(_packages);
    }

    [Fact]
    public async Task Activate_ListsInstalledPackages()
    {
        _packages.GetInstalledPackages().Returns([Installed("Repaint", "Painter"), Installed("Scenarios", "Writer")]);

        await _dialog.Activate();

        Assert.Equal(["Repaint", "Scenarios"], _dialog.Packages.Select(row => row.Name));
        Assert.False(_dialog.HasNoPackages);
        Assert.False(_dialog.UninstallCommand.CanExecute(null));
    }

    [Fact]
    public async Task Activate_WithNoRecords_SaysSo()
    {
        _packages.GetInstalledPackages().Returns([]);

        await _dialog.Activate();

        Assert.True(_dialog.HasNoPackages);
    }

    [Fact]
    public async Task Search_MatchesNameOrAuthor()
    {
        _packages.GetInstalledPackages().Returns([Installed("Repaint", "Painter"), Installed("Scenarios", "Writer")]);
        await _dialog.Activate();

        _dialog.SearchTerm = "writer";

        Assert.Equal(["Scenarios"], _dialog.Packages.Select(row => row.Name));
    }

    [Fact]
    public async Task Uninstall_ClosesWithTheSelectedPackage()
    {
        var package = Installed("Repaint", "Painter");
        _packages.GetInstalledPackages().Returns([package]);
        await _dialog.Activate();
        object? result = null;
        _dialog.CloseRequested += closed => result = closed;

        _dialog.SelectedPackage = _dialog.Packages[0];
        _dialog.UninstallCommand.Execute(null);

        Assert.Same(package, result);
    }

    private static InstalledPackage Installed(string name, string author)
    {
        return new InstalledPackage
        {
            Name = name,
            Author = author,
            Files = ["Assets/File.bin"],
            HasInstallBackup = false,
        };
    }
}
