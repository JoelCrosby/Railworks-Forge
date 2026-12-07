using System.Security.Cryptography;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Serialization;
using RailworksForge.Core.Tests.Support;

namespace RailworksForge.Core.Tests;

// serz64.exe is stood in for by a converter that marks the XML it was given, and backups go to a folder of the test's
// own; both are process-wide, so these run apart from other tests.
[Collection(nameof(GameDirectoryServiceTests))]
public sealed class ScenarioWriterTests : IDisposable
{
    private const string BinaryMarker = "converted:";

    private readonly DirectoryInfo _game = Directory.CreateTempSubdirectory("railworks-game-");
    private readonly DirectoryInfo _backups = Directory.CreateTempSubdirectory("railworks-backups-");
    private readonly string _routeId = $"route-{Guid.NewGuid():N}";
    private readonly Scenario _scenario;

    public ScenarioWriterTests()
    {
        Paths.OverrideGameDirectory(_game.FullName);
        BackupLocations.RootOverride = _backups.FullName;
        Serz.NativeConverterOverride = ConvertByMarking;

        _scenario = CreateScenario();
        Directory.CreateDirectory(_scenario.DirectoryPath);
    }

    public void Dispose()
    {
        Serz.NativeConverterOverride = null;
        BackupLocations.RootOverride = null;
        Paths.OverrideGameDirectory(string.Empty);
        _game.Delete(recursive: true);
        _backups.Delete(recursive: true);

        var cached = Path.Join(Paths.CacheOutputPath, "Content", "Routes", _routeId);

        if (Directory.Exists(cached))
        {
            Directory.Delete(cached, recursive: true);
        }

        TestFiles.DeleteEmptyCacheFolders();
    }

    [Fact]
    public async Task Save_ReplacesTheBinaryAndPropertiesWithTheirHashes()
    {
        WriteScenarioFile("Scenario.bin", "old binary");
        WriteScenarioFile("ScenarioProperties.xml", "old properties");

        await ScenarioWriter.Save(_scenario, Document("Scenario", "edited"), Document("Properties", "edited"));

        var binary = ReadScenarioFile("Scenario.bin");

        Assert.StartsWith(BinaryMarker, binary);
        Assert.Contains("edited", binary);
        Assert.Contains("edited", ReadScenarioFile("ScenarioProperties.xml"));
        Assert.Equal(Hash("Scenario.bin"), File.ReadAllBytes(ScenarioPath("Scenario.bin.MD5")));
        Assert.Equal(Hash("ScenarioProperties.xml"), File.ReadAllBytes(ScenarioPath("ScenarioProperties.xml.MD5")));
        Assert.Equal(
            ["Scenario.bin", "Scenario.bin.MD5", "ScenarioProperties.xml", "ScenarioProperties.xml.MD5"],
            ListScenarioFiles());
    }

    [Fact]
    public async Task Save_WhenThePropertiesCantBeReplaced_KeepsTheSavedBinary()
    {
        WriteScenarioFile("Scenario.bin", "old binary");
        Directory.CreateDirectory(ScenarioPath("ScenarioProperties.xml"));
        var savedVersion = _scenario.SavedVersion;

        var error = await Record.ExceptionAsync(() =>
            ScenarioWriter.Save(_scenario, Document("Scenario", "edited"), Document("Properties", "edited")));

        Assert.True(error is IOException or UnauthorizedAccessException, $"Expected a failed save, got {error}");
        Assert.Equal("old binary", ReadScenarioFile("Scenario.bin"));
        // The editor checks this version before saving, so a failed save can be tried again.
        Assert.Equal(savedVersion, _scenario.SavedVersion);
        Assert.Equal(["Scenario.bin"], ListScenarioFiles());
    }

    [Fact]
    public async Task Save_WhenTheConversionFails_ChangesNothing()
    {
        WriteScenarioFile("Scenario.bin", "old binary");
        WriteScenarioFile("ScenarioProperties.xml", "old properties");
        Serz.NativeConverterOverride = (_, _, _) => throw new InvalidOperationException("serz failed");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ScenarioWriter.Save(_scenario, Document("Scenario", "edited"), Document("Properties", "edited")));

        Assert.Equal("old binary", ReadScenarioFile("Scenario.bin"));
        Assert.Equal("old properties", ReadScenarioFile("ScenarioProperties.xml"));
        Assert.Equal(["Scenario.bin", "ScenarioProperties.xml"], ListScenarioFiles());
    }

    [Fact]
    public async Task Save_LeavesAnExportedScenarioBinXmlAlone()
    {
        WriteScenarioFile("Scenario.bin", "old binary");
        WriteScenarioFile("Scenario.bin.xml", "exported");

        await ScenarioWriter.Save(_scenario, Document("Scenario", "edited"), Document("Properties", "edited"));

        Assert.Equal("exported", ReadScenarioFile("Scenario.bin.xml"));
    }

    [Fact]
    public async Task Save_WithOnlyPropertiesEdited_LeavesTheBinaryAlone()
    {
        WriteScenarioFile("Scenario.bin", "old binary");

        await ScenarioWriter.Save(_scenario, null, Document("Properties", "edited"));

        Assert.Equal("old binary", ReadScenarioFile("Scenario.bin"));
        Assert.Contains("edited", ReadScenarioFile("ScenarioProperties.xml"));
    }

    [Fact]
    public async Task ConvertXmlToBin_ReplacesTheBinaryAfterBackingItUp()
    {
        WriteScenarioFile("Scenario.bin", "old binary");
        WriteScenarioFile("Scenario.bin.xml", "<cRecordSet>exported</cRecordSet>");

        await _scenario.ConvertXmlToBin();

        var backup = Assert.Single(BackupFiles.List(_scenario.BackupDirectory));

        Assert.Equal(BackupReason.FileConversion, backup.Reason);
        Assert.Contains("Scenario.bin", backup.Files);
        Assert.Equal(BinaryMarker + "<cRecordSet>exported</cRecordSet>", ReadScenarioFile("Scenario.bin"));
        Assert.Equal(Hash("Scenario.bin"), File.ReadAllBytes(ScenarioPath("Scenario.bin.MD5")));
        Assert.Equal(["Scenario.bin", "Scenario.bin.MD5", "Scenario.bin.xml"], ListScenarioFiles());
    }

    [Fact]
    public async Task ConvertXmlToBin_WhenTheConversionFails_KeepsTheBinary()
    {
        WriteScenarioFile("Scenario.bin", "old binary");
        WriteScenarioFile("Scenario.bin.xml", "<cRecordSet>exported</cRecordSet>");
        Serz.NativeConverterOverride = (_, _, _) => throw new InvalidOperationException("serz failed");

        await Assert.ThrowsAsync<InvalidOperationException>(_scenario.ConvertXmlToBin);

        Assert.Equal("old binary", ReadScenarioFile("Scenario.bin"));
    }

    // Marks the XML rather than converting it, so a test can tell which XML ended up in which binary.
    private static async Task ConvertByMarking(string inputPath, string outputPath, CancellationToken token)
    {
        var xml = await File.ReadAllTextAsync(inputPath, token);

        await File.WriteAllTextAsync(outputPath, BinaryMarker + xml, token);
    }

    private static IDocument Document(string root, string text)
    {
        return XmlParser.ParseDocument(
            $"""<c{root} xmlns:d="http://www.kuju.com/TnT/2003/Delta"><Text d:type="cDeltaString">{text}</Text></c{root}>""");
    }

    private Scenario CreateScenario()
    {
        var routeDirectory = Path.Join(_game.FullName, "Content", "Routes", _routeId);
        var route = new Route
        {
            Id = _routeId,
            Name = "Route",
            RoutePropertiesPath = Path.Join(routeDirectory, "RouteProperties.xml"),
            DirectoryPath = routeDirectory,
            PackagingType = PackagingType.Unpacked,
        };
        var directory = Path.Join(routeDirectory, "Scenarios", "scenario");

        return new Scenario
        {
            Id = "scenario",
            Route = route,
            Name = "Scenario",
            Locomotive = "Locomotive",
            Duration = 60,
            Rating = 1,
            DirectoryPath = directory,
            ScenarioPropertiesPath = Path.Join(directory, "ScenarioProperties.xml"),
            AssetPath = AssetPath.Empty,
        };
    }

    private string ScenarioPath(string name)
    {
        return Path.Join(_scenario.DirectoryPath, name);
    }

    private void WriteScenarioFile(string name, string content)
    {
        File.WriteAllText(ScenarioPath(name), content);
    }

    private string ReadScenarioFile(string name)
    {
        return File.ReadAllText(ScenarioPath(name));
    }

    private byte[] Hash(string name)
    {
        return MD5.HashData(File.ReadAllBytes(ScenarioPath(name)));
    }

    private List<string> ListScenarioFiles()
    {
        return Directory
            .EnumerateFiles(_scenario.DirectoryPath)
            .Select(path => Path.GetFileName(path)!)
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
