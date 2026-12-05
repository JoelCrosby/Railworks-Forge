using System.IO.Compression;

using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.Core.Tests;

public sealed class ScenarioDuplicationTests : IDisposable
{
    private const string OriginalId = "015f0f97-f971-482b-be35-ef9a20a40c2c";

    private readonly DirectoryInfo _routeDirectory = Directory.CreateTempSubdirectory("railworks-duplicate-");
    private readonly ScenarioService _service = new(new EmptyScenarioDatabase());

    public void Dispose()
    {
        _routeDirectory.Delete(recursive: true);
    }

    [Fact]
    public async Task Duplicate_CopiesTheFolderUnderANewIdAndName()
    {
        WriteLooseFile("ScenarioProperties.xml", PropertiesXml("Night Freight", workshopId: 3141592));
        WriteLooseFile("Scenario.bin", "scenario");
        WriteLooseFile("InitialSave.bin", "initial");
        WriteLooseFile("En/Strings.lan", "strings");
        WriteLooseFile("CurrentSave.bin", "in progress");
        var original = Assert.Single(_service.GetScenarios(CreateRoute()));

        var copy = await _service.Duplicate(original, "Night Freight (copy)", CancellationToken.None);

        var copiedFiles = Directory
            .EnumerateFiles(copy.DirectoryPath, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(copy.DirectoryPath, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);

        Assert.NotEqual(OriginalId, copy.Id);
        Assert.True(Guid.TryParse(copy.Id, out _));
        Assert.Equal(Path.Join(_routeDirectory.FullName, "Scenarios", copy.Id), copy.DirectoryPath);
        Assert.Equal("Night Freight (copy)", copy.Name);
        Assert.Equal(0ul, copy.WorkshopId);
        Assert.Equal(
            [
                "En/Strings.lan",
                "InitialSave.bin",
                "Scenario.bin",
                "ScenarioProperties.xml",
                "ScenarioProperties.xml.MD5",
            ],
            copiedFiles);
        Assert.Equal("scenario", File.ReadAllText(Path.Join(copy.DirectoryPath, "Scenario.bin")));
        Assert.Equal(
            "Night Freight",
            Assert.Single(_service.GetScenarios(CreateRoute()), scenario => scenario.Id == OriginalId).Name);
    }

    [Fact]
    public async Task Duplicate_WritesBothFormsOfTheNewId()
    {
        WriteLooseFile("ScenarioProperties.xml", PropertiesXml("Night Freight"));
        var original = Assert.Single(_service.GetScenarios(CreateRoute()));

        var copy = await _service.Duplicate(original, "Copy", CancellationToken.None);

        var properties = File.ReadAllText(Path.Join(copy.DirectoryPath, "ScenarioProperties.xml"));
        var bytes = Guid.Parse(copy.Id).ToByteArray();

        Assert.Contains($">{BitConverter.ToUInt64(bytes, 0)}</e>", properties);
        Assert.Contains($">{BitConverter.ToUInt64(bytes, 8)}</e>", properties);
        Assert.DoesNotContain(OriginalId, properties);
    }

    [Fact]
    public async Task Duplicate_GivesEveryNamedLanguageTheNewName()
    {
        WriteLooseFile("ScenarioProperties.xml", PropertiesXml("Night Freight", germanName: "Nachtgüterzug"));
        var original = Assert.Single(_service.GetScenarios(CreateRoute()));

        var copy = await _service.Duplicate(original, "Copy", CancellationToken.None);

        var properties = File.ReadAllText(Path.Join(copy.DirectoryPath, "ScenarioProperties.xml"));

        Assert.DoesNotContain("Nachtgüterzug", properties);
        Assert.Contains("<German d:type=\"cDeltaString\">Copy</German>", properties);
        Assert.Contains("<French d:type=\"cDeltaString\"></French>", properties);
    }

    [Fact]
    public async Task Duplicate_PackedScenario_CopiesItsArchivedFilesWithLooseEditsOverThem()
    {
        var properties = PropertiesXml("Packed");

        WritePackedFiles(
            ("ScenarioProperties.xml", properties),
            ("Scenario.bin", "packed"),
            ("InitialSave.bin", "initial"));
        WriteLooseFile("Scenario.bin", "edited");
        var original = Assert.Single(_service.GetScenarios(CreateRoute()));

        var copy = await _service.Duplicate(original, "Packed (copy)", CancellationToken.None);

        Assert.Equal("edited", File.ReadAllText(Path.Join(copy.DirectoryPath, "Scenario.bin")));
        Assert.Equal("initial", File.ReadAllText(Path.Join(copy.DirectoryPath, "InitialSave.bin")));
        Assert.Equal(PackagingType.Unpacked, copy.PackagingType);
        Assert.Equal(ScenarioArchive.None, copy.RouteArchive);
    }

    [Fact]
    public async Task Duplicate_WithoutProperties_LeavesNoFolderBehind()
    {
        WriteLooseFile("ScenarioProperties.xml", PropertiesXml("Night Freight"));
        var original = Assert.Single(_service.GetScenarios(CreateRoute()));
        File.Delete(Path.Join(original.DirectoryPath, "ScenarioProperties.xml"));
        WriteLooseFile("Scenario.bin", "scenario");

        await Assert.ThrowsAsync<FileNotFoundException>(
            () => _service.Duplicate(original, "Copy", CancellationToken.None));

        var scenariosDirectory = Path.Join(_routeDirectory.FullName, "Scenarios");

        Assert.Equal([OriginalId], Directory.EnumerateDirectories(scenariosDirectory).Select(Path.GetFileName));
    }

    private Route CreateRoute()
    {
        return new Route
        {
            Id = _routeDirectory.Name,
            Name = "Route",
            RoutePropertiesPath = Path.Join(_routeDirectory.FullName, "RouteProperties.xml"),
            DirectoryPath = _routeDirectory.FullName,
            PackagingType = PackagingType.Unpacked,
        };
    }

    private void WriteLooseFile(string relativePath, string content)
    {
        var path = Path.Join(_routeDirectory.FullName, "Scenarios", OriginalId, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private void WritePackedFiles(params (string Path, string Content)[] files)
    {
        using var archive = ZipFile.Open(Path.Join(_routeDirectory.FullName, "MainContent.ap"), ZipArchiveMode.Create);

        foreach (var (path, content) in files)
        {
            using var writer = new StreamWriter(archive.CreateEntry($"Scenarios/{OriginalId}/{path}").Open());

            writer.Write(content);
        }
    }

    private static string PropertiesXml(string name, ulong workshopId = 0, string germanName = "")
    {
        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cScenarioProperties xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0" d:id="1">
                <ID>
                    <cGUID>
                        <UUID>
                            <e d:type="sUInt64">5200524458478997399</e>
                            <e d:type="sUInt64">3174092297334633918</e>
                        </UUID>
                        <DevString d:type="cDeltaString">{OriginalId}</DevString>
                    </cGUID>
                </ID>
                <DisplayName>
                    <Localisation-cUserLocalisedString>
                        <English d:type="cDeltaString">{name}</English>
                        <French d:type="cDeltaString"></French>
                        <German d:type="cDeltaString">{germanName}</German>
                    </Localisation-cUserLocalisedString>
                </DisplayName>
                <WorkshopId d:type="sUInt64">{workshopId}</WorkshopId>
            </cScenarioProperties>
            """;
    }
}
