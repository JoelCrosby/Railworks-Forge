using System.IO.Compression;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Tests;

[Collection(nameof(GameDirectoryServiceTests))]
public sealed class BackupBeforeOverwriteTests : IDisposable
{
    private const string RouteId = "a1b2c3d4-route";
    private const string ScenarioId = "e5f6a7b8-scenario";

    private readonly DirectoryInfo _game = Directory.CreateTempSubdirectory("railworks-game-");
    private readonly DirectoryInfo _backups = Directory.CreateTempSubdirectory("railworks-backups-");

    public BackupBeforeOverwriteTests()
    {
        Paths.OverrideGameDirectory(_game.FullName);
        BackupLocations.RootOverride = _backups.FullName;
    }

    public void Dispose()
    {
        Paths.OverrideGameDirectory(string.Empty);
        BackupLocations.RootOverride = null;
        _game.Delete(recursive: true);
        _backups.Delete(recursive: true);
    }

    [Fact]
    public void AScenarioFile_BacksUpTheWholeScenarioFolder()
    {
        var scenarioDirectory = Path.Join("Content", "Routes", RouteId, "Scenarios", ScenarioId);
        var binary = WriteGameFile(Path.Join(scenarioDirectory, "Scenario.bin"));
        WriteGameFile(Path.Join(scenarioDirectory, "ScenarioProperties.xml"));

        BackupFiles.CreateBeforeOverwrite(binary, BackupReason.FileConversion);

        var backup = Assert.Single(BackupFiles.List(BackupLocations.ForScenario(ScenarioId)));

        Assert.Equal(BackupReason.FileConversion, backup.Reason);
        Assert.Equal(["Scenario.bin", "ScenarioProperties.xml"], backup.Files.Order());
    }

    [Fact]
    public void ARouteFile_BacksUpOnlyThatFileWithTheRoute()
    {
        var tracks = WriteGameFile(Path.Join("Content", "Routes", RouteId, "Networks", "Tracks.bin"));
        WriteGameFile(Path.Join("Content", "Routes", RouteId, "RouteProperties.xml"));

        BackupFiles.CreateBeforeOverwrite(tracks, BackupReason.FileConversion);

        var backup = Assert.Single(BackupFiles.List(BackupLocations.ForRoute(RouteId)));

        Assert.Equal(["Networks/Tracks.bin"], backup.Files);
    }

    [Fact]
    public void AFileOutsideTheRoutes_IsBackedUpByName()
    {
        var blueprint = WriteGameFile(Path.Join("Assets", "Kuju", "RailSimulator", "Wagon.bin"));

        BackupFiles.CreateBeforeOverwrite(blueprint, BackupReason.FileConversion);

        var backup = Assert.Single(BackupFiles.List(BackupLocations.ForFile("Wagon.bin")));

        Assert.Equal(["Wagon.bin"], backup.Files);
    }

    [Fact]
    public void AFileThatDoesNotExistYet_MakesNoBackup()
    {
        var missing = Path.Join(_game.FullName, "Content", "Routes", RouteId, "Networks", "Tracks.bin");

        BackupFiles.CreateBeforeOverwrite(missing, BackupReason.FileConversion);

        Assert.Empty(Directory.GetFiles(_backups.FullName, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void APackedScenario_BacksUpItsArchivedFiles()
    {
        var scenario = WritePackedScenario();
        var scenarioDirectory = scenario.DirectoryPath;

        scenario.CreateBackup(BackupReason.ScenarioSave);

        var backup = Assert.Single(BackupFiles.List(BackupLocations.ForScenario(ScenarioId)));

        Assert.False(Directory.Exists(scenarioDirectory));
        Assert.Equal(["Scenario.bin", "ScenarioProperties.xml"], backup.Files.Order());
    }

    [Fact]
    public async Task APackedScenarioBackup_RestoresTheArchivedFilesOverLaterEdits()
    {
        var scenario = WritePackedScenario();
        scenario.CreateBackup(BackupReason.ScenarioSave);
        var editedBinary = Path.Join(scenario.DirectoryPath, "Scenario.bin");
        Directory.CreateDirectory(scenario.DirectoryPath);
        File.WriteAllText(editedBinary, "edited");

        var backup = Assert.Single(BackupFiles.List(BackupLocations.ForScenario(ScenarioId)));
        await BackupFiles.Restore(backup, scenario.DirectoryPath, CancellationToken.None);

        Assert.Equal("archived binary", await File.ReadAllTextAsync(editedBinary));
    }

    [Fact]
    public void APackedScenarioWithLooseEdits_BacksUpTheLooseFileInPlaceOfTheArchivedOne()
    {
        var scenario = WritePackedScenario();
        Directory.CreateDirectory(scenario.DirectoryPath);
        File.WriteAllText(Path.Join(scenario.DirectoryPath, "Scenario.bin"), "edited");

        scenario.CreateBackup(BackupReason.ScenarioSave);

        var backup = Assert.Single(BackupFiles.List(BackupLocations.ForScenario(ScenarioId)));
        using var archive = ZipFile.OpenRead(backup.Path);
        using var reader = new StreamReader(archive.GetEntry("Scenario.bin")!.Open());

        Assert.Equal(["Scenario.bin", "ScenarioProperties.xml"], backup.Files.Order());
        Assert.Equal("edited", reader.ReadToEnd());
    }

    [Fact]
    public void APackedScenarioWithOnlyLooseProperties_BacksUpTheArchivedBinaryToo()
    {
        var packed = WritePackedScenario();
        var looseProperties = Path.Join(packed.DirectoryPath, "ScenarioProperties.xml");
        var editedProperties = PropertiesXml("Edited");
        Directory.CreateDirectory(packed.DirectoryPath);
        File.WriteAllText(looseProperties, editedProperties);
        var scenario = Scenario.New(packed.Route, packed.AssetPath)!;

        scenario.CreateBackup(BackupReason.ScenarioSave);

        var backup = Assert.Single(BackupFiles.List(BackupLocations.ForScenario(ScenarioId)));
        using var archive = ZipFile.OpenRead(backup.Path);
        using var binary = new StreamReader(archive.GetEntry("Scenario.bin")!.Open());
        using var properties = new StreamReader(archive.GetEntry("ScenarioProperties.xml")!.Open());

        Assert.Equal("Edited", scenario.Name);
        Assert.Equal(["Scenario.bin", "ScenarioProperties.xml"], backup.Files.Order());
        Assert.Equal("archived binary", binary.ReadToEnd());
        Assert.Equal(editedProperties, properties.ReadToEnd());
    }

    private Scenario WritePackedScenario()
    {
        var routeDirectory = Path.Join(_game.FullName, "Content", "Routes", RouteId);
        var archivePath = Path.Join(routeDirectory, "MainContent.ap");
        var propertiesEntry = $"Scenarios/{ScenarioId}/ScenarioProperties.xml";

        Directory.CreateDirectory(routeDirectory);

        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            WriteEntry(archive, propertiesEntry, PropertiesXml("Packed"));
            WriteEntry(archive, $"Scenarios/{ScenarioId}/Scenario.bin", "archived binary");
            WriteEntry(archive, "Scenarios/other-scenario/Scenario.bin", "another scenario");
        }

        var route = new Route
        {
            Id = RouteId,
            Name = "Route",
            RoutePropertiesPath = Path.Join(routeDirectory, "RouteProperties.xml"),
            DirectoryPath = routeDirectory,
            PackagingType = PackagingType.Packed,
        };
        var assetPath = new AssetPath { Path = archivePath, IsArchivePath = true, ArchivePath = propertiesEntry };

        return Scenario.New(route, assetPath)!;
    }

    private static string PropertiesXml(string name)
    {
        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cScenarioProperties xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0" d:id="1">
                <ID><cGUID><DevString d:type="cDeltaString">{ScenarioId}</DevString></cGUID></ID>
                <DisplayName><Localisation-cUserLocalisedString><English d:type="cDeltaString">{name}</English></Localisation-cUserLocalisedString></DisplayName>
            </cScenarioProperties>
            """;
    }

    private static void WriteEntry(ZipArchive archive, string name, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());

        writer.Write(content);
    }

    private string WriteGameFile(string relativePath)
    {
        var path = Path.Join(_game.FullName, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, relativePath);

        return path;
    }
}
