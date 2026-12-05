using System.IO.Compression;
using System.Text;

using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;
using RailworksForge.Core.Packaging;

namespace RailworksForge.Core.Tests;

[Collection(nameof(GameDirectoryServiceTests))]
public sealed class PackageInstallTests : IDisposable
{
    private const string ExistingFile = "Assets/Kuju/RailSimulator/RailVehicles/Wagon.bin";
    private const string NewFile = "Assets/Repaints/Livery/RailVehicles/Blue/Wagon.bin";

    private readonly DirectoryInfo _game = Directory.CreateTempSubdirectory("railworks-game-");
    private readonly DirectoryInfo _backups = Directory.CreateTempSubdirectory("railworks-backups-");
    private readonly DirectoryInfo _downloads = Directory.CreateTempSubdirectory("railworks-downloads-");
    private readonly IProgress<InstallProgress> _progress = new Progress<InstallProgress>();

    public PackageInstallTests()
    {
        Directory.CreateDirectory(Path.Join(_game.FullName, "Assets"));
        Directory.CreateDirectory(Path.Join(_game.FullName, "Content"));
        Paths.OverrideGameDirectory(_game.FullName);
        BackupLocations.RootOverride = _backups.FullName;
    }

    public void Dispose()
    {
        Paths.OverrideGameDirectory(string.Empty);
        BackupLocations.RootOverride = null;
        _game.Delete(recursive: true);
        _backups.Delete(recursive: true);
        _downloads.Delete(recursive: true);
    }

    [Fact]
    public async Task Preview_ListsTheFilesThePackageWouldReplace()
    {
        WriteGameFile(ExistingFile, "original");
        var package = CreatePackage("Repaint", (ExistingFile, "repainted"), (NewFile, "blue"));

        var preview = await Packager.Preview(package, CancellationToken.None);

        var replaced = Assert.Single(preview.ReplacedFiles);

        Assert.Equal(ExistingFile, replaced.Replace('\\', '/'));
        Assert.Equal(2, preview.FileCount);
        Assert.Equal("original".Length, preview.ReplacedSize);
        Assert.Equal("Tester", preview.Author);
        Assert.False(preview.IsAlreadyInstalled);
        Assert.Equal("original", ReadGameFile(ExistingFile));
    }

    [Fact]
    public async Task Install_BacksUpTheFilesItReplacesAndRecordsThePackage()
    {
        WriteGameFile(ExistingFile, "original");
        var package = CreatePackage("Repaint", (ExistingFile, "repainted"), (NewFile, "blue"));

        await new Packager().InstallPackage(package, backUpReplacedFiles: true, _progress);

        var backup = Assert.Single(BackupFiles.List(BackupLocations.ForPackage("Repaint")));
        var installed = Assert.Single(InstalledPackages.List());

        Assert.Equal("repainted", ReadGameFile(ExistingFile));
        Assert.Equal("blue", ReadGameFile(NewFile));
        Assert.Equal(BackupReason.PackageInstall, backup.Reason);
        Assert.Equal([ExistingFile], backup.Files);
        Assert.Equal("Repaint", installed.Name);
        Assert.Equal("Tester", installed.Author);
        Assert.Equal(2, installed.Files.Count);
        Assert.True(installed.HasInstallBackup);
        Assert.True((await Packager.Preview(package, CancellationToken.None)).IsAlreadyInstalled);
    }

    [Fact]
    public async Task Install_WithoutBackup_MakesNone()
    {
        WriteGameFile(ExistingFile, "original");
        var package = CreatePackage("Repaint", (ExistingFile, "repainted"));

        await new Packager().InstallPackage(package, backUpReplacedFiles: false, _progress);

        Assert.Empty(BackupFiles.List(BackupLocations.ForPackage("Repaint")));
        Assert.False(Assert.Single(InstalledPackages.List()).HasInstallBackup);
    }

    [Fact]
    public async Task Uninstall_DeletesItsFilesAndPutsBackWhatItReplaced()
    {
        WriteGameFile(ExistingFile, "original");
        var package = CreatePackage("Repaint", (ExistingFile, "repainted"), (NewFile, "blue"));
        await new Packager().InstallPackage(package, backUpReplacedFiles: true, _progress);

        var result = await InstalledPackages.Uninstall(Assert.Single(InstalledPackages.List()), CancellationToken.None);

        Assert.Equal("original", ReadGameFile(ExistingFile));
        Assert.False(File.Exists(GamePath(NewFile)));
        Assert.False(Directory.Exists(GamePath("Assets/Repaints/Livery")));
        Assert.True(Directory.Exists(GamePath("Assets/Repaints")));
        Assert.Empty(InstalledPackages.List());
        Assert.Empty(BackupFiles.List(BackupLocations.ForPackage("Repaint")));
        Assert.Equal(2, result.DeletedFiles);
        Assert.Equal(1, result.RestoredFiles);
        Assert.Equal(0, result.SharedFiles);
    }

    [Fact]
    public async Task Uninstall_KeepsFilesAnotherPackageAlsoInstalled()
    {
        var shared = "Assets/Kuju/RailSimulator/Shared.bin";
        var first = CreatePackage("First", (shared, "first"), (NewFile, "blue"));
        var second = CreatePackage("Second", (shared, "second"));
        await new Packager().InstallPackage(first, backUpReplacedFiles: true, _progress);
        await new Packager().InstallPackage(second, backUpReplacedFiles: true, _progress);
        var firstPackage = InstalledPackages.List().Single(package => package.Name == "First");

        var result = await InstalledPackages.Uninstall(firstPackage, CancellationToken.None);

        Assert.Equal("second", ReadGameFile(shared));
        Assert.False(File.Exists(GamePath(NewFile)));
        Assert.Equal(1, result.SharedFiles);
        Assert.Equal("Second", Assert.Single(InstalledPackages.List()).Name);
    }

    [Fact]
    public async Task Uninstall_DoesNotRestoreABackupFromALaterUnrecordedInstall()
    {
        var package = CreatePackage("Repaint", (NewFile, "blue"));
        await new Packager().InstallPackage(package, backUpReplacedFiles: true, _progress);
        var recordPath = GamePath("PackageInfo/Repaint.pi");
        File.SetLastWriteTimeUtc(recordPath, DateTime.UtcNow.AddDays(-1));
        WriteGameFile(ExistingFile, "original");
        var backupDirectory = BackupLocations.ForPackage("Repaint");
        var existingFile = GamePath(ExistingFile);

        BackupFiles.Create(backupDirectory, _game.FullName, [existingFile], BackupReason.PackageInstall);
        WriteGameFile(ExistingFile, "edited");

        var result = await InstalledPackages.Uninstall(Assert.Single(InstalledPackages.List()), CancellationToken.None);

        Assert.Equal(0, result.RestoredFiles);
        Assert.Equal("edited", ReadGameFile(ExistingFile));
    }

    [Fact]
    public void List_SkipsARecordWithOnlyAHeader()
    {
        WriteGameFile("PackageInfo/Broken.pi", "1\nAuthor\n0");

        Assert.Empty(InstalledPackages.List());
    }

    [Fact]
    public async Task Uninstall_AfterARetriedInstall_RestoresTheFilesFromBeforeTheFirstAttempt()
    {
        var backupDirectory = BackupLocations.ForPackage("Repaint");
        var package = CreatePackage("Repaint", (ExistingFile, "blue"));
        WriteGameFile(ExistingFile, "original");
        BackupFiles.Create(backupDirectory, _game.FullName, [GamePath(ExistingFile)], BackupReason.PackageInstall);
        MakeOlder(Assert.Single(BackupFiles.List(backupDirectory)));
        WriteGameFile(ExistingFile, "blue");
        await new Packager().InstallPackage(package, backUpReplacedFiles: true, _progress);

        var result = await InstalledPackages.Uninstall(Assert.Single(InstalledPackages.List()), CancellationToken.None);

        Assert.Equal(1, result.RestoredFiles);
        Assert.Equal("original", ReadGameFile(ExistingFile));
        Assert.Empty(BackupFiles.List(backupDirectory));
    }

    [Fact]
    public void CreateBackup_UnreadableFile_LeavesNoBackupBehind()
    {
        var backupDirectory = Path.Join(_backups.FullName, "partial");
        WriteGameFile(ExistingFile, "original");
        WriteGameFile(NewFile, "locked");
        using var locked = new FileStream(GamePath(NewFile), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var files = new[] { GamePath(ExistingFile), GamePath(NewFile) };

        Assert.ThrowsAny<IOException>(
            () => BackupFiles.Create(backupDirectory, _game.FullName, files, BackupReason.PackageInstall));
        Assert.Empty(Directory.EnumerateFiles(backupDirectory));
    }

    private static void MakeOlder(BackupArchive backup)
    {
        var timestamp = DateTimeOffset.UtcNow.AddHours(-1).ToString(
            "yyyy-MM-dd_HH-mm-ss",
            System.Globalization.CultureInfo.InvariantCulture);
        var olderPath = Path.Join(Path.GetDirectoryName(backup.Path), $"backup-{timestamp}-older.zip");

        File.Move(backup.Path, olderPath);
    }

    [Fact]
    public async Task Install_SplitsThePackagedRouteListIntoEachRoutesProperties()
    {
        var routeXml = "\0\0" + RouteEntry("route-one", "Line One") + RouteEntry("route-two", "Line Two");
        var package = CreatePackage("Routes", ("Content/Routes/Route.xml", routeXml));

        var preview = await Packager.Preview(package, CancellationToken.None);
        await new Packager().InstallPackage(package, backUpReplacedFiles: true, _progress);

        var first = ReadGameFile("Content/Routes/route-one/RouteProperties.xml");
        var second = ReadGameFile("Content/Routes/route-two/RouteProperties.xml");

        Assert.Equal(2, preview.FileCount);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?>", first);
        Assert.Contains("xmlns:d=\"http://www.kuju.com/TnT/2003/Delta\" d:version=\"1.0\" d:id=\"1\"", first);
        Assert.Contains("Line One", first);
        Assert.Contains("Line Two", second);
        Assert.EndsWith("\t\t</cRouteProperties>" + Environment.NewLine, second);
    }

    private static string RouteEntry(string id, string name)
    {
        return $"""
            <cRouteProperties d:id="1">
                <ID><cGUID><DevString d:type="cDeltaString">{id}</DevString></cGUID></ID>
                <DisplayName>{name}</DisplayName>
            """ + "\t\t</cRouteProperties>";
    }

    private string CreatePackage(string name, params (string Path, string Content)[] files)
    {
        var path = Path.Join(_downloads.FullName, $"{name}.rwp");
        var author = Encoding.UTF8.GetBytes("Tester");

        using var zip = new MemoryStream();

        using (var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (filePath, content) in files)
            {
                using var writer = new StreamWriter(archive.CreateEntry(filePath.Replace('/', '\\')).Open());

                writer.Write(content);
            }
        }

        using var output = File.Create(path);

        output.WriteByte((byte)author.Length);
        output.Write(author);
        output.WriteByte((byte)Protection.Unprotected);
        output.Write(zip.ToArray());

        return path;
    }

    private string GamePath(string relativePath)
    {
        return Path.Join(_game.FullName, relativePath);
    }

    private void WriteGameFile(string relativePath, string content)
    {
        var path = GamePath(relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private string ReadGameFile(string relativePath)
    {
        return File.ReadAllText(GamePath(relativePath));
    }
}
