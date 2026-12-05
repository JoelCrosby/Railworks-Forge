using NSubstitute;

using RailworksForge.Core.Packaging;
using RailworksForge.Core.Serialization;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class ToolsMenuViewModelTests
{
    private readonly ToolsActivity _tools = new();
    private readonly IStoragePickerService _picker = Substitute.For<IStoragePickerService>();
    private readonly ISerzFileService _serz = Substitute.For<ISerzFileService>();
    private readonly IPackageInstallService _packages = Substitute.For<IPackageInstallService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly ToolsMenuViewModel _toolsMenu;

    public ToolsMenuViewModelTests()
    {
        _toolsMenu = new ToolsMenuViewModel(_tools, _picker, _serz, _packages, _dialogs);
    }

    [Fact]
    public async Task ConvertBinToXml_ConvertsThePickedFile()
    {
        _picker.PickFile(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns("/scenario/Scenario.bin");

        await _toolsMenu.ConvertBinToXmlCommand.ExecuteAsync(null);

        await _serz.Received(1).ConvertBinToXml("/scenario/Scenario.bin", Arg.Any<CancellationToken>());
        Assert.False(_toolsMenu.Operations.IsLoading);
    }

    [Fact]
    public async Task ConvertBinToXml_OffersOnlyBinaryFiles()
    {
        await _toolsMenu.ConvertBinToXmlCommand.ExecuteAsync(null);

        await _picker.Received(1).PickFile(Arg.Any<string>(), Arg.Is<FileTypeFilter>(filter => filter.Patterns.SequenceEqual(new[] { "*.bin" })));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("/scenario/Scenario.xml")]
    public async Task ConvertBinToXml_WithoutABinaryFile_DoesNothing(string? pickedPath)
    {
        _picker.PickFile(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns(pickedPath);

        await _toolsMenu.ConvertBinToXmlCommand.ExecuteAsync(null);

        await _serz.DidNotReceiveWithAnyArgs().ConvertBinToXml(default!, default);
    }

    [Fact]
    public async Task ConvertXmlToBin_ConvertsThePickedFile()
    {
        _picker.PickFile(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns("/scenario/Scenario.xml");

        await _toolsMenu.ConvertXmlToBinCommand.ExecuteAsync(null);

        await _serz.Received(1).ConvertXmlToBin("/scenario/Scenario.xml", Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("/scenario/Scenario.bin")]
    public async Task ConvertXmlToBin_WithoutAnXmlFile_DoesNothing(string? pickedPath)
    {
        _picker.PickFile(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns(pickedPath);

        await _toolsMenu.ConvertXmlToBinCommand.ExecuteAsync(null);

        await _serz.DidNotReceiveWithAnyArgs().ConvertXmlToBin(default!, default);
    }

    [Fact]
    public async Task ConvertFailure_IsShownOnTheToolsOperation()
    {
        _picker.PickFile(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns("/scenario/Scenario.bin");
        _serz.ConvertBinToXml(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromException<string>(new IOException("Corrupt file")));

        await _toolsMenu.ConvertBinToXmlCommand.ExecuteAsync(null);

        Assert.Equal("Corrupt file", _toolsMenu.Operations.ErrorMessage);
    }

    [Fact]
    public async Task InstallPackage_ShowsWhatEachPackageReplacesThenInstallsWithTheChosenBackup()
    {
        List<string> files = ["/downloads/one.rwp", "/downloads/two.rpk"];
        var previews = new List<PackagePreview> { Preview("one", replacedFiles: 3), Preview("two", replacedFiles: 0) };
        var dialogs = new List<InstallPackagesViewModel>();
        _picker.PickFiles(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns(files);
        _packages.Preview(files, Arg.Any<CancellationToken>()).Returns(previews);
        _dialogs.Show(Arg.Do<InstallPackagesViewModel>(dialogs.Add)).Returns(
            new InstallPackagesChoice(BackUpReplacedFiles: false));
        _tools.Progress.IsVisible = true;

        await _toolsMenu.InstallPackageCommand.ExecuteAsync(null);

        var dialog = Assert.Single(dialogs);

        Assert.Equal(["one", "two"], dialog.Packages.Select(package => package.Name));
        Assert.True(dialog.ReplacesFiles);
        await _packages.Received(1).Install(files, false, Arg.Any<IProgress<InstallProgress>>());
        Assert.False(_tools.Progress.IsVisible);
        Assert.False(_toolsMenu.Operations.IsLoading);
    }

    [Fact]
    public async Task InstallPackage_Dismissed_InstallsNothing()
    {
        _picker.PickFiles(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns(["/downloads/one.rwp"]);
        var preview = Preview("one", replacedFiles: 1);

        _packages.Preview(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>()).Returns([preview]);
        _dialogs.Show(Arg.Any<InstallPackagesViewModel>()).Returns((InstallPackagesChoice?)null);

        await _toolsMenu.InstallPackageCommand.ExecuteAsync(null);

        await _packages.DidNotReceiveWithAnyArgs().Install(default!, default, default!);
    }

    [Fact]
    public async Task InstallPackage_UnreadablePackage_ShowsTheErrorWithoutInstalling()
    {
        _picker.PickFiles(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns(["/downloads/one.rwp"]);
        _packages.Preview(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<List<PackagePreview>>(new InvalidDataException("Not a package")));

        await _toolsMenu.InstallPackageCommand.ExecuteAsync(null);

        Assert.Equal("Not a package", _toolsMenu.Operations.ErrorMessage);
        await _dialogs.DidNotReceiveWithAnyArgs().Show(Arg.Any<InstallPackagesViewModel>());
        await _packages.DidNotReceiveWithAnyArgs().Install(default!, default, default!);
    }

    [Fact]
    public async Task InstallPackage_WithNoFilesPicked_DoesNothing()
    {
        _picker.PickFiles(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns([]);

        await _toolsMenu.InstallPackageCommand.ExecuteAsync(null);

        await _packages.DidNotReceiveWithAnyArgs().Preview(default!, default);
    }

    [Fact]
    public async Task UninstallPackage_Confirmed_UninstallsTheChosenPackage()
    {
        var package = Installed("Repaint", hasInstallBackup: true);
        var questions = new List<ConfirmationDialogViewModel>();
        GivenChosenPackage(package);
        _dialogs.Show(Arg.Do<ConfirmationDialogViewModel>(questions.Add)).Returns(true);

        await _toolsMenu.UninstallPackageCommand.ExecuteAsync(null);

        var question = Assert.Single(questions);

        Assert.Contains(Strings.uninstall_restores_replaced_files.CurrentValue, question.BodyText);
        await _packages.Received(1).Uninstall(
            package,
            Arg.Any<IProgress<InstallProgress>>(),
            Arg.Any<CancellationToken>());
        Assert.False(_toolsMenu.Operations.IsLoading);
    }

    [Fact]
    public async Task UninstallPackage_WithoutABackup_SaysReplacedFilesStayDeleted()
    {
        var questions = new List<ConfirmationDialogViewModel>();
        GivenChosenPackage(Installed("Repaint", hasInstallBackup: false));
        _dialogs.Show(Arg.Do<ConfirmationDialogViewModel>(questions.Add)).Returns(false);

        await _toolsMenu.UninstallPackageCommand.ExecuteAsync(null);

        Assert.Contains(Strings.uninstall_without_backup.CurrentValue, Assert.Single(questions).BodyText);
    }

    [Fact]
    public async Task UninstallPackage_NotConfirmed_UninstallsNothing()
    {
        GivenChosenPackage(Installed("Repaint", hasInstallBackup: true));
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(false);

        await _toolsMenu.UninstallPackageCommand.ExecuteAsync(null);

        await _packages.DidNotReceiveWithAnyArgs().Uninstall(default!, default!, default);
    }

    private void GivenChosenPackage(InstalledPackage package)
    {
        var dialog = new UninstallPackageViewModel(_packages);

        _dialogs.Create<UninstallPackageViewModel>().Returns(dialog);
        _dialogs.Show(dialog).Returns(package);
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

    private static InstalledPackage Installed(string name, bool hasInstallBackup)
    {
        return new InstalledPackage
        {
            Name = name,
            Author = "Tester",
            Files = ["Assets/File.bin"],
            HasInstallBackup = hasInstallBackup,
        };
    }

    [Fact]
    public async Task InstallPackage_WhileAnotherToolIsRunning_DoesNotInterruptIt()
    {
        var release = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        _picker.PickFile(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns("/scenario/Scenario.bin");
        _picker.PickFiles(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns(["/downloads/one.rwp"]);
        _serz.ConvertBinToXml(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(release.Task);
        var conversion = _toolsMenu.ConvertBinToXmlCommand.ExecuteAsync(null);

        await _toolsMenu.InstallPackageCommand.ExecuteAsync(null);

        Assert.True(_toolsMenu.Operations.IsLoading);
        await _packages.DidNotReceiveWithAnyArgs().Preview(default!, default);

        release.SetResult("/scenario/Scenario.bin.xml");
        await conversion;
    }
}
