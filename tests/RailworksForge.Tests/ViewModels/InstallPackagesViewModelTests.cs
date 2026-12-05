using RailworksForge.Core.Packaging;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class InstallPackagesViewModelTests
{
    [Fact]
    public void Rows_DescribeWhatEachPackageWrites()
    {
        var newPackage = Preview("new", replacedFiles: 0);
        var repaint = Preview("repaint", replacedFiles: 2);
        var dialog = new InstallPackagesViewModel([newPackage, repaint]);

        var newFiles = string.Format(Strings.package_file_count.CurrentValue, 10);

        Assert.Equal(string.Format(Strings.package_adds_files.CurrentValue, newFiles), dialog.Packages[0].StatusText);
        Assert.False(dialog.Packages[0].ReplacesFiles);
        Assert.True(dialog.Packages[1].ReplacesFiles);
        Assert.Equal(["Assets/File0.bin", "Assets/File1.bin"], dialog.Packages[1].ListedReplacedFiles);
        Assert.True(dialog.ReplacesFiles);
    }

    [Fact]
    public void Install_IsUnavailableWhenEveryPackageIsAlreadyInstalled()
    {
        var installed = Preview("installed", replacedFiles: 2) with { IsAlreadyInstalled = true };
        var dialog = new InstallPackagesViewModel([installed]);

        Assert.False(dialog.InstallCommand.CanExecute(null));
        Assert.False(dialog.ReplacesFiles);
        Assert.Equal(Strings.package_already_installed_skipped.CurrentValue, dialog.Packages[0].StatusText);
    }

    [Fact]
    public void Install_ClosesWithTheBackupChoice()
    {
        var dialog = new InstallPackagesViewModel([Preview("repaint", replacedFiles: 1)]);
        object? result = null;
        dialog.CloseRequested += closed => result = closed;

        dialog.BackUpReplacedFiles = false;
        dialog.InstallCommand.Execute(null);

        Assert.Equal(new InstallPackagesChoice(BackUpReplacedFiles: false), result);
    }

    [Fact]
    public void ManyReplacedFiles_ListsTheFirstAndCountsTheRest()
    {
        var dialog = new InstallPackagesViewModel([Preview("big", replacedFiles: 60)]);

        Assert.Equal(50, dialog.Packages[0].ListedReplacedFiles.Count);
        Assert.True(dialog.Packages[0].HasUnlistedReplacedFiles);
        var moreText = string.Format(Strings.package_more_replaced_files.CurrentValue, 10);

        Assert.Equal(moreText, dialog.Packages[0].UnlistedReplacedFilesText);
    }

    private static PackagePreview Preview(string name, int replacedFiles)
    {
        return new PackagePreview
        {
            PackagePath = $"/downloads/{name}.rwp",
            Name = name,
            Author = "Tester",
            IsAlreadyInstalled = false,
            FileCount = 10,
            ReplacedFiles = Enumerable.Range(0, replacedFiles).Select(index => $"Assets/File{index}.bin").ToList(),
            ReplacedSize = replacedFiles * 100,
        };
    }
}
