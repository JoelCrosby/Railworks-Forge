using System.IO.Compression;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Config;
using RailworksForge.Core.Consists;
using RailworksForge.Core.Exceptions;
using RailworksForge.Core.Extensions;

namespace RailworksForge.Core.Tests;

public class RobustnessTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("railworks-robustness-");

    public void Dispose()
    {
        _root.Delete(recursive: true);
    }

    [Fact]
    public void ReadConfigFile_WithInvalidJson_KeepsACopyAndUsesDefaults()
    {
        var path = Path.Join(_root.FullName, "settings.json");
        var defaults = new ConfigurationOptions { UseInternalSerz = false };

        File.WriteAllText(path, "{ not json");

        var options = Configuration.ReadConfigFile(path, defaults, Configuration.JsonContext.ConfigurationOptions);
        var unreadableCopies = Directory.GetFiles(_root.FullName, "settings.json.unreadable-*");
        var rewritten = Configuration.ReadConfigFile(path, new ConfigurationOptions(), Configuration.JsonContext.ConfigurationOptions);

        Assert.Same(defaults, options);
        Assert.Equal("{ not json", File.ReadAllText(Assert.Single(unreadableCopies)));
        Assert.False(rewritten.UseInternalSerz);
    }

    [Fact]
    public void ReadConfigFile_WhenMissing_WritesTheDefaults()
    {
        var path = Path.Join(_root.FullName, "nested", "settings.json");

        Configuration.ReadConfigFile(path, new ConfigurationOptions(), Configuration.JsonContext.ConfigurationOptions);

        Assert.True(File.Exists(path));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public async Task ParseEditableDocument_WithMalformedXml_CanBeReadButNotSaved()
    {
        const string malformed = "<cScenarioProperties><DisplayName>Broken</DisplayName><Rating>3</cScenarioProperties>";

        var document = await XmlParser.ParseEditableDocumentAsync(malformed, "ScenarioProperties.xml");
        var copy = XmlParser.Copy(document);

        var exception = Assert.Throws<XmlException>(() => XmlParser.ThrowIfMalformed(document));

        Assert.Equal("Broken", document.QuerySelector("DisplayName")?.TextContent);
        Assert.Contains("ScenarioProperties.xml", exception.Message);
        Assert.Throws<XmlException>(() => XmlParser.ThrowIfMalformed(copy));
    }

    [Fact]
    public async Task ParseEditableDocument_WithValidXml_Parses()
    {
        const string valid = """<?xml version="1.0" encoding="utf-8"?><cScenarioProperties><Rating>3</Rating></cScenarioProperties>""";

        var document = await XmlParser.ParseEditableDocumentAsync(valid, "ScenarioProperties.xml");

        XmlParser.ThrowIfMalformed(document);

        Assert.Equal("3", document.QuerySelector("Rating")?.TextContent);
    }

    [Fact]
    public void ExtractDirectory_WithoutOverwrite_KeepsFilesAlreadyOnDisk()
    {
        var archivePath = Path.Join(_root.FullName, "MainContent.ap");

        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            WriteEntry(archive, "Scenarios/edited/ScenarioProperties.xml", "archived");
            WriteEntry(archive, "Scenarios/new/ScenarioProperties.xml", "archived");
        }

        var editedPath = Path.Join(_root.FullName, "Scenarios", "edited", "ScenarioProperties.xml");

        Directory.CreateDirectory(Path.GetDirectoryName(editedPath)!);
        File.WriteAllText(editedPath, "edited");

        Archives.ExtractDirectory(archivePath, "Scenarios", overwrite: false);

        var newPath = Path.Join(_root.FullName, "Scenarios", "new", "ScenarioProperties.xml");

        Assert.Equal("edited", File.ReadAllText(editedPath));
        Assert.Equal("archived", File.ReadAllText(newPath));
    }

    [Fact]
    public async Task PreloadConsistParse_WhenTheLocoIsNotInstalled_StillListsTheConsist()
    {
        var document = XmlParser.ParseDocument("""
            <cConsistBlueprint xmlns:d="http://www.kuju.com/TnT/2003/Delta">
                <ConsistEntry>
                    <cConsistEntry>
                        <BlueprintID>
                            <iBlueprintLibrary-cAbsoluteBlueprintID>
                                <BlueprintSetID>
                                    <iBlueprintLibrary-cBlueprintSetID>
                                        <Provider d:type="cDeltaString">MissingProvider</Provider>
                                        <Product d:type="cDeltaString">MissingProduct</Product>
                                    </iBlueprintLibrary-cBlueprintSetID>
                                </BlueprintSetID>
                                <BlueprintID d:type="cDeltaString">RailVehicles\Missing\Loco.xml</BlueprintID>
                            </iBlueprintLibrary-cAbsoluteBlueprintID>
                        </BlueprintID>
                        <Flipped d:type="cDeltaString">eFalse</Flipped>
                    </cConsistEntry>
                </ConsistEntry>
            </cConsistBlueprint>
            """);

        var consist = await PreloadConsist.Parse(document.DocumentElement);

        Assert.NotNull(consist);
        Assert.Equal("MissingProvider", consist.Blueprint.BlueprintSetIdProvider);
        Assert.Equal("Loco", consist.DisplayName);
    }

    [Fact]
    public void GetBackupArchiveName_UsesA24HourSortableTimestamp()
    {
        var name = Utilities.GetBackupArchiveName();

        Assert.Matches(@"^backup-\d{4}-\d{2}-\d{2}_\d{2}-\d{2}-\d{2}-[0-9a-f]{6}\.zip$", name);
    }

    [Fact]
    public void SelectLocalisedStringContent_KeepsLinesApart()
    {
        var document = XmlParser.ParseDocument("""
            <Root>
                <Description>
                    <Localisation-cUserLocalisedString>
                        <English>First sentence.
            Second sentence.</English>
                    </Localisation-cUserLocalisedString>
                </Description>
            </Root>
            """);

        var description = document.DocumentElement.SelectLocalisedStringContent("Description");

        Assert.Equal("First sentence. Second sentence.", description);
    }

        private static void WriteEntry(ZipArchive archive, string name, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());

        writer.Write(content);
    }
}
