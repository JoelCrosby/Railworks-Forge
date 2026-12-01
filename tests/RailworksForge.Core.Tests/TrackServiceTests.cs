using System.IO.Compression;
using System.Text;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Routes;

namespace RailworksForge.Core.Tests;

public sealed class TrackServiceTests : IDisposable
{
    // Serz binaries keep their class names as plain text between the binary data.
    private const string TrackSection = "SERZ\u0001cBlueprintLoader\u0002cTrackSectionBlueprint\u0003Name";
    private const string Scenery = "SERZ\u0001cBlueprintLoader\u0002cSceneryBlueprint\u0003Name";
    private const string Signal = "SERZ\u0001cBlueprintLoader\u0002cAnimSignalBlueprint\u0003Name";

    private readonly DirectoryInfo _product = Directory.CreateTempSubdirectory("railworks-product-");

    public void Dispose()
    {
        _product.Delete(recursive: true);

        // Archived track blueprints are saved to the app's cache, under this test's unique product name.
        var cached = Path.Join(Paths.CacheOutputPath, "archived-blueprints", "Kuju", _product.Name);

        if (Directory.Exists(cached))
        {
            Directory.Delete(cached, recursive: true);
        }
    }

    [Fact]
    public void ReadTrackBlueprints_KeepsTheSamePathFromDifferentProductsApart()
    {
        var document = XmlParser.ParseDocument(TracksXml(
            ("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            ("RSC", "SettleCarlisle", @"RailNetwork\Track\Timber.xml"),
            ("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            ("Kuju", "RailSimulator", @"RailNetwork\Track\Slab.xml")));

        var blueprints = Route.ReadTrackBlueprints(document);

        Assert.Collection(
            blueprints,
            timber =>
            {
                Assert.Equal("Kuju", timber.Blueprint.BlueprintSetIdProvider);
                Assert.Equal(2, timber.Count);
            },
            timber =>
            {
                Assert.Equal("RSC", timber.Blueprint.BlueprintSetIdProvider);
                Assert.Equal(1, timber.Count);
            },
            slab => Assert.Equal(@"RailNetwork\Track\Slab.xml", slab.Blueprint.BlueprintId));
    }

    [Fact]
    public void ReadTrack_NamesATrackSectionByItsDisplayName()
    {
        var document = XmlParser.ParseDocument(BlueprintXml("cTrackSectionBlueprint", "Concrete sleepers"));

        var track = TrackService.ReadTrack(Blueprint(@"RailNetwork\Track\Concrete.xml"), document);

        Assert.Equal("Concrete sleepers", track?.Name);
    }

    [Fact]
    public void ReadTrack_FallsBackToTheBlueprintName()
    {
        var document = XmlParser.ParseDocument(BlueprintXml("cTrackSectionBlueprint", displayName: null));

        var track = TrackService.ReadTrack(Blueprint(@"RailNetwork\Track\Concrete.xml"), document);

        Assert.Equal("Internal name", track?.Name);
    }

    [Theory]
    [InlineData("cSceneryBlueprint")]
    [InlineData("cLoftSectionBlueprint")]
    [InlineData("cAnimSignalBlueprint")]
    public void ReadTrack_SkipsBlueprintsThatAreNotTrack(string blueprintType)
    {
        var document = XmlParser.ParseDocument(BlueprintXml(blueprintType, "Buffer stop"));

        Assert.Null(TrackService.ReadTrack(Blueprint(@"RailNetwork\Track\Buffer.xml"), document));
    }

    [Fact]
    public void GetLooseTrackBlueprints_FindsTrackSectionsWithoutACrossSectionBesideThem()
    {
        // As left by a track pack that repoints a route's blueprints at its own cross-sections.
        CreateFile("RailNetwork/Track/track01_conc.bin", TrackSection);
        CreateFile("RailNetwork/Track/insulator.bin", Scenery);
        CreateFile("RailNetwork/Signals/Home.bin", Signal);

        var blueprint = Assert.Single(TrackService.GetLooseTrackBlueprints("DTG", _product)).Key;

        Assert.Equal(@"RailNetwork\Track\track01_conc.xml", blueprint.BlueprintId);
        Assert.Equal(_product.Name, blueprint.BlueprintSetIdProduct);
    }

    [Fact]
    public void GetLooseTrackBlueprints_KeepsBinInFolderNamesAndMatchesExtensionsInAnyCase()
    {
        CreateFile("Track/old.binaries/Timber.BIN", TrackSection);

        var blueprint = Assert.Single(TrackService.GetLooseTrackBlueprints("Kuju", _product)).Key;

        Assert.Equal(@"Track\old.binaries\Timber.xml", blueprint.BlueprintId);
    }

    [Fact]
    public void GetArchivedTrackBlueprints_ReadsTopLevelAndNestedArchives()
    {
        CreateArchive("Main.ap",
            ("RailNetwork/Track/Timber.bin", TrackSection),
            ("RailNetwork/Track/Buffer.bin", Scenery),
            ("Scenery/Tree.bin", TrackSection));
        CreateArchive("RailNetwork/Track/Extra.ap", ("Slab/Slab.bin", TrackSection));
        CreateArchive("RailNetwork/Track/Full.ap", ("RailNetwork/Track/Ballast/Ballast.bin", TrackSection));

        var blueprints = TrackService
            .GetArchivedTrackBlueprints("Kuju", _product)
            .Keys
            .Select(blueprint => blueprint.BlueprintId)
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                @"RailNetwork\Track\Ballast\Ballast.xml",
                @"RailNetwork\Track\Slab\Slab.xml",
                @"RailNetwork\Track\Timber.xml",
            ],
            blueprints);
    }

    [Fact]
    public void GetArchivedTrackBlueprints_SkipsArchivesThatCannotBeRead()
    {
        CreateFile("Broken.ap", "not a zip");
        CreateArchive("Main.ap", ("Track/Timber.bin", TrackSection));

        var blueprint = Assert.Single(TrackService.GetArchivedTrackBlueprints("Kuju", _product)).Key;

        Assert.Equal(@"Track\Timber.xml", blueprint.BlueprintId);
    }

    [Fact]
    public void GetArchivedTrackBlueprints_SavesEachTrackForReadingWithoutTheArchive()
    {
        CreateArchive("Main.ap", ("RailNetwork/Track/Timber.bin", TrackSection));

        var (blueprint, binaryPath) = Assert.Single(TrackService.GetArchivedTrackBlueprints("Kuju", _product));

        Assert.Equal(blueprint.ArchivedBinaryCachePath, binaryPath);
        Assert.Equal(TrackSection, File.ReadAllText(binaryPath));
    }

    [Fact]
    public void BlueprintComparer_MatchesLooseAndArchivedCopiesInAnyCase()
    {
        CreateFile("RailNetwork/Track/Timber.bin", TrackSection);
        CreateArchive("Main.ap", ("railnetwork/track/TIMBER.bin", TrackSection));

        var loose = TrackService.GetLooseTrackBlueprints("Kuju", _product);
        var archived = TrackService.GetArchivedTrackBlueprints("Kuju", _product);

        Assert.True(loose.ContainsKey(Assert.Single(archived).Key));
    }

    [Theory]
    [InlineData(TrackSection, true)]
    [InlineData(Scenery, false)]
    [InlineData(Signal, false)]
    [InlineData("", false)]
    public void IsTrackSectionBinary_LooksForTheTrackSectionClass(string content, bool expected)
    {
        Assert.Equal(expected, TrackService.IsTrackSectionBinary(Encoding.ASCII.GetBytes(content)));
    }

    private static Blueprint Blueprint(string blueprintId)
    {
        return new Blueprint
        {
            BlueprintSetIdProvider = "Kuju",
            BlueprintSetIdProduct = "RailSimulator",
            BlueprintId = blueprintId,
        };
    }

    private void CreateFile(string relativePath, string content)
    {
        var path = Path.Join(_product.FullName, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private void CreateArchive(string relativePath, params (string Name, string Content)[] entries)
    {
        var path = Path.Join(_product.FullName, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);

        foreach (var (name, content) in entries)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());

            writer.Write(content);
        }
    }

    private static string TracksXml(params (string Provider, string Product, string BlueprintId)[] sections)
    {
        var elements = sections.Select(section => $"""
            <Network-cSectionGenericProperties>
                <BlueprintID>
                    <iBlueprintLibrary-cAbsoluteBlueprintID>
                        <BlueprintSetID>
                            <iBlueprintLibrary-cBlueprintSetID>
                                <Provider d:type="cDeltaString">{section.Provider}</Provider>
                                <Product d:type="cDeltaString">{section.Product}</Product>
                            </iBlueprintLibrary-cBlueprintSetID>
                        </BlueprintSetID>
                        <BlueprintID d:type="cDeltaString">{section.BlueprintId}</BlueprintID>
                    </iBlueprintLibrary-cAbsoluteBlueprintID>
                </BlueprintID>
            </Network-cSectionGenericProperties>
            """);

        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cRecordSet xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0">
                {string.Join(Environment.NewLine, elements)}
            </cRecordSet>
            """;
    }

    private static string BlueprintXml(string blueprintType, string? displayName)
    {
        var localised = displayName is null
            ? "<Localisation-cUserLocalisedString><English/><Other/></Localisation-cUserLocalisedString>"
            : $"""<Localisation-cUserLocalisedString><English d:type="cDeltaString">{displayName}</English><Other/></Localisation-cUserLocalisedString>""";

        return $"""
            <?xml version="1.0" encoding="utf-8"?>
            <cBlueprintLoader xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0">
                <Blueprint>
                    <{blueprintType}>
                        <Name d:type="cDeltaString">Internal name</Name>
                        <DisplayName>{localised}</DisplayName>
                    </{blueprintType}>
                </Blueprint>
            </cBlueprintLoader>
            """;
    }
}
