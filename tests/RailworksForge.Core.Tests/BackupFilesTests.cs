using System.IO.Compression;
using System.Security.Cryptography;

using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Tests.Support;

namespace RailworksForge.Core.Tests;

public sealed class BackupFilesTests : IDisposable
{
    private const string PropertiesXml = """
        <?xml version="1.0" encoding="utf-8"?>
        <cRouteProperties xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0">
            <ID><cGUID><DevString d:type="cDeltaString">route</DevString></cGUID></ID>
            <DisplayName>
                <Localisation-cUserLocalisedString>
                    <English d:type="cDeltaString">{0}</English>
                    <Other/>
                    <Key d:type="cDeltaString">851655f5-aec6-4434-bdee-00e7bdafc9e2</Key>
                </Localisation-cUserLocalisedString>
            </DisplayName>
        </cRouteProperties>
        """;

    private readonly DirectoryInfo _source = Directory.CreateTempSubdirectory("railworks-source-");
    private readonly DirectoryInfo _backups = Directory.CreateTempSubdirectory("railworks-backups-");

    public void Dispose()
    {
        _source.Delete(recursive: true);
        _backups.Delete(recursive: true);
    }

    [Fact]
    public void Create_RecordsTheReasonAndFilesRelativeToTheRoot()
    {
        var tracks = WriteSourceFile("Networks/Tracks.bin", "tracks");
        var properties = WriteSourceFile("RouteProperties.xml", "properties");
        var missing = Path.Join(_source.FullName, "RouteInformation", "Image.png");

        BackupFiles.Create(
            _backups.FullName,
            _source.FullName,
            [tracks, properties, missing],
            BackupReason.TrackReplacement);

        var backup = Assert.Single(BackupFiles.List(_backups.FullName));

        Assert.Equal(BackupReason.TrackReplacement, backup.Reason);
        Assert.Equal(["Networks/Tracks.bin", "RouteProperties.xml"], backup.Files.Order());
    }

    [Fact]
    public async Task Create_WithAnArchive_BacksUpAFileThatIsOnlyArchivedAndRestoresItLoose()
    {
        var properties = WriteSourceFile("RouteProperties.xml", "loose properties");
        var tracks = Path.Join(_source.FullName, "Networks", "Tracks.bin");
        var archivePath = Path.Join(_source.FullName, "MainContent.ap");

        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            TestFiles.WriteEntry(archive, "Networks/Tracks.bin", "archived tracks");
            TestFiles.WriteEntry(archive, "RouteProperties.xml", "archived properties");
        }

        BackupFiles.Create(
            _backups.FullName,
            _source.FullName,
            [tracks, properties],
            archivePath,
            BackupReason.TrackReplacement);

        var backup = Assert.Single(BackupFiles.List(_backups.FullName));

        WriteSourceFile("Networks/Tracks.bin", "replaced tracks");
        WriteSourceFile("RouteProperties.xml", "replaced properties");

        await BackupFiles.Restore(backup, _source.FullName, CancellationToken.None);

        Assert.Equal(["Networks/Tracks.bin", "RouteProperties.xml"], backup.Files.Order());
        Assert.Equal("archived tracks", File.ReadAllText(tracks));
        Assert.Equal("loose properties", File.ReadAllText(properties));
    }

    [Fact]
    public void Create_WithAnArchiveMissingTheFile_MakesNoBackup()
    {
        var tracks = Path.Join(_source.FullName, "Networks", "Tracks.bin");
        var archivePath = Path.Join(_source.FullName, "MainContent.ap");

        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            TestFiles.WriteEntry(archive, "RouteProperties.xml", "archived properties");
        }

        BackupFiles.Create(_backups.FullName, _source.FullName, [tracks], archivePath, BackupReason.TrackReplacement);

        Assert.Empty(BackupFiles.List(_backups.FullName));
    }

    [Fact]
    public void Create_MakesNoBackupWhenNoFileExists()
    {
        var missing = Path.Join(_source.FullName, "Networks", "Tracks.bin");

        BackupFiles.Create(_backups.FullName, _source.FullName, [missing], BackupReason.TrackReplacement);

        Assert.Empty(Directory.GetFiles(_backups.FullName));
    }

    [Fact]
    public void List_SkipsABackupThatCannotBeOpened()
    {
        var tracks = WriteSourceFile("Networks/Tracks.bin", "tracks");
        BackupFiles.Create(_backups.FullName, _source.FullName, [tracks], BackupReason.TrackReplacement);
        var lockedPath = Path.Join(_backups.FullName, "backup-2020-01-01_00-00-00-locked.zip");
        File.Copy(Assert.Single(BackupFiles.List(_backups.FullName)).Path, lockedPath);
        using var locked = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var backup = Assert.Single(BackupFiles.List(_backups.FullName));

        Assert.NotEqual(lockedPath, backup.Path);
    }

    [Fact]
    public void List_ReadsOlderBackupsAsUnknownAndOrdersNewestFirst()
    {
        WriteSourceFile("Scenario.bin", "scenario");
        var olderArchive = Path.Join(_backups.FullName, "backup-2026-11-28_18-40-02-4d5e6f.zip");
        var newerArchive = Path.Join(_backups.FullName, "backup-2026-12-05_09-12-44-1a2b3c.zip");

        ZipFile.CreateFromDirectory(_source.FullName, olderArchive);
        ZipFile.CreateFromDirectory(_source.FullName, newerArchive);
        File.WriteAllText(Path.Join(_backups.FullName, "backup-2026-12-06_10-00-00-000000.zip"), "not a zip");
        File.WriteAllText(Path.Join(_backups.FullName, "original-image.png"), "image");

        var backups = BackupFiles.List(_backups.FullName);

        Assert.Equal(2, backups.Count);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 9, 12, 44, TimeSpan.Zero), backups[0].CreatedAt);
        Assert.Equal(new DateTimeOffset(2026, 11, 28, 18, 40, 2, TimeSpan.Zero), backups[1].CreatedAt);
        Assert.All(backups, backup => Assert.Equal(BackupReason.Unknown, backup.Reason));
    }

    [Fact]
    public void List_ReturnsNothingWhenTheFolderDoesNotExist()
    {
        var missing = Path.Join(_backups.FullName, "missing");

        Assert.Empty(BackupFiles.List(missing));
    }

    [Fact]
    public async Task Restore_ReplacesBackedUpFilesAndKeepsFilesAddedSince()
    {
        WriteSourceFile("Scenario.bin", "original");
        BackupFiles.CreateFromDirectory(_backups.FullName, _source.FullName, BackupReason.ScenarioSave);
        WriteSourceFile("Scenario.bin", "edited");
        WriteSourceFile("Scenario.bin.xml", "exported");
        var backup = Assert.Single(BackupFiles.List(_backups.FullName));

        await BackupFiles.Restore(backup, _source.FullName, CancellationToken.None);

        Assert.Equal("original", ReadSourceFile("Scenario.bin"));
        Assert.Equal("exported", ReadSourceFile("Scenario.bin.xml"));
        Assert.DoesNotContain(Directory.GetFiles(_source.FullName), path => path.EndsWith(".forge-restore"));
    }

    [Fact]
    public async Task Restore_UpdatesAHashFileTheBackupDidNotHold()
    {
        var scenario = WriteSourceFile("Scenario.bin", "original");
        BackupFiles.CreateFromDirectory(_backups.FullName, _source.FullName, BackupReason.ScenarioSave);
        WriteSourceFile("Scenario.bin", "edited");
        await Paths.CreateMd5HashFile(scenario);
        var backup = Assert.Single(BackupFiles.List(_backups.FullName));

        await BackupFiles.Restore(backup, _source.FullName, CancellationToken.None);

        var expectedHash = MD5.HashData(File.ReadAllBytes(scenario));
        var writtenHash = File.ReadAllBytes(Path.Join(_source.FullName, "Scenario.bin.MD5"));

        Assert.Equal(expectedHash, writtenHash);
    }

    [Fact]
    public async Task Restore_RefusesAnEntryOutsideTheFolderAndChangesNothing()
    {
        WriteSourceFile("Scenario.bin", "current");
        var backupPath = Path.Join(_backups.FullName, "backup-2026-12-05_09-12-44-1a2b3c.zip");

        using (var archive = ZipFile.Open(backupPath, ZipArchiveMode.Create))
        {
            TestFiles.WriteEntry(archive, "Scenario.bin", "restored");
            TestFiles.WriteEntry(archive, "../outside.txt", "escaped");
        }

        var backup = Assert.Single(BackupFiles.List(_backups.FullName));

        await Assert.ThrowsAsync<InvalidDataException>(
            () => BackupFiles.Restore(backup, _source.FullName, CancellationToken.None));

        Assert.Equal("current", ReadSourceFile("Scenario.bin"));
        Assert.False(File.Exists(Path.Join(_source.Parent!.FullName, "outside.txt")));
    }

    [Fact]
    public async Task RouteRestore_BacksUpTheFilesItReplacesAndRereadsTheName()
    {
        var service = new RouteService();
        var route = new Route
        {
            Id = _source.Name,
            Name = "Edited Name",
            RoutePropertiesPath = Path.Join(_source.FullName, "RouteProperties.xml"),
            DirectoryPath = _source.FullName,
            PackagingType = PackagingType.Unpacked,
            BackupDirectory = _backups.FullName,
        };

        WriteSourceFile("RouteProperties.xml", string.Format(PropertiesXml, "Original Name"));
        route.CreateBackup(BackupReason.RouteDetails);
        WriteSourceFile("RouteProperties.xml", string.Format(PropertiesXml, "Edited Name"));
        var backup = Assert.Single(service.GetBackups(route));

        var restored = await service.RestoreBackup(route, backup, CancellationToken.None);

        var backups = service.GetBackups(route);
        var beforeRestore = Assert.Single(backups, candidate => candidate.Reason is BackupReason.BeforeRestore);

        Assert.Equal("Original Name", restored.Name);
        Assert.Equal(2, backups.Count);
        Assert.Equal(["RouteProperties.xml"], beforeRestore.Files);
    }

    private string WriteSourceFile(string relativePath, string content)
    {
        var path = Path.Join(_source.FullName, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);

        return path;
    }

    private string ReadSourceFile(string relativePath)
    {
        return File.ReadAllText(Path.Join(_source.FullName, relativePath));
    }
}
