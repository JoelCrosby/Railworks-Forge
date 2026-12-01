using System.IO.Compression;
using System.Text;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Routes;
using RailworksForge.Xml;

namespace RailworksForge.Core.Tests;

public sealed class TrackServiceTests : IDisposable
{
    // Serz binaries keep their class names as plain text between the binary data.
    private const string TrackSectionText = "SERZ\u0001cBlueprintLoader\u0002cTrackSectionBlueprint\u0003Name";
    private const string SceneryText = "SERZ\u0001cBlueprintLoader\u0002cSceneryBlueprint\u0003Name";
    private const string SignalText = "SERZ\u0001cBlueprintLoader\u0002cAnimSignalBlueprint\u0003Name";

    // Kuju/RailSimulator's bath_temp_track01 and gen_track_gravel_mask, a track section and a scenery blueprint
    // from the same track folder.
    private static readonly byte[] TrackSection = GetResourceBytes("TrackSection.bin");
    private static readonly byte[] SceneryInTrackFolder = GetResourceBytes("SceneryInTrackFolder.bin");

    private const string TrackSectionName = "Track Bath Wood Old";

    private readonly DirectoryInfo _product = Directory.CreateTempSubdirectory("railworks-product-");

    public void Dispose()
    {
        _product.Delete(recursive: true);
    }

    [Fact]
    public void ReadTrackBlueprints_KeepsTheSamePathFromDifferentProductsApart()
    {
        var blueprints = Route.ReadTrackBlueprints(
        [
            Blueprint("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            Blueprint("RSC", "SettleCarlisle", @"RailNetwork\Track\Timber.xml"),
            Blueprint("Kuju", "RailSimulator", @"RailNetwork\Track\Timber.xml"),
            Blueprint("Kuju", "RailSimulator", @"RailNetwork\Track\Slab.xml"),
        ]);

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
    public void ReadTrackBlueprints_CountsTheSectionsTheConvertedXmlLays()
    {
        var expected = ReadSectionsFromConvertedXml("RouteTracks.bin.xml");

        var blueprints = Route.ReadTrackBlueprints(RouteTrackReader.Enumerate(GetResourceBytes("RouteTracks.bin")));

        Assert.True(expected.Count > 1);
        Assert.Equal(expected, blueprints.ToDictionary(track => track.Blueprint, track => track.Count));
    }

    [Fact]
    public void ReadTrackBlueprints_ReadsTracksSavedAsXml()
    {
        var expected = ReadSectionsFromConvertedXml("RouteTracks.bin.xml");

        var blueprints = Route.ReadTrackBlueprints(RouteTrackReader.Enumerate(GetResourceBytes("RouteTracks.bin.xml")));

        Assert.Equal(expected, blueprints.ToDictionary(track => track.Blueprint, track => track.Count));
    }

    [Fact]
    public void RouteTrackReader_ReadsOnlyEachSectionsOwnBlueprint()
    {
        var data = Encoding.UTF8.GetBytes("""
            <?xml version="1.0" encoding="utf-8"?>
            <cRecordSet xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0">
                <Network-cSectionGenericProperties>
                    <BlueprintID>
                        <iBlueprintLibrary-cAbsoluteBlueprintID>
                            <BlueprintSetID>
                                <iBlueprintLibrary-cBlueprintSetID>
                                    <Provider d:type="cDeltaString">Kuju</Provider>
                                    <Product d:type="cDeltaString">RailSimulator</Product>
                                </iBlueprintLibrary-cBlueprintSetID>
                            </BlueprintSetID>
                            <BlueprintID d:type="cDeltaString">RailNetwork\Track\Timber.xml</BlueprintID>
                        </iBlueprintLibrary-cAbsoluteBlueprintID>
                    </BlueprintID>
                    <SecondaryBlueprintID>
                        <iBlueprintLibrary-cAbsoluteBlueprintID>
                            <BlueprintSetID>
                                <iBlueprintLibrary-cBlueprintSetID>
                                    <Provider d:type="cDeltaString">Kuju</Provider>
                                    <Product d:type="cDeltaString">RailSimulator</Product>
                                </iBlueprintLibrary-cBlueprintSetID>
                            </BlueprintSetID>
                            <BlueprintID d:type="cDeltaString">RailNetwork\Track\Slab.xml</BlueprintID>
                        </iBlueprintLibrary-cAbsoluteBlueprintID>
                    </SecondaryBlueprintID>
                </Network-cSectionGenericProperties>
            </cRecordSet>
            """);

        var blueprint = Assert.Single(RouteTrackReader.Enumerate(data));

        Assert.Equal(@"RailNetwork\Track\Timber.xml", blueprint.BlueprintId);
    }

    [Fact]
    public void ReadName_NamesATrackSectionBinaryByItsDisplayName()
    {
        Assert.Equal(TrackSectionName, TrackSectionReader.ReadName(TrackSection, TrackSection.Length));
    }

    [Fact]
    public void ReadName_ReadsOnlyTheGivenLengthOfAPooledBuffer()
    {
        var buffer = new byte[TrackSection.Length + 64];

        TrackSection.CopyTo(buffer, 0);
        buffer.AsSpan(TrackSection.Length).Fill(0xFF);

        Assert.Equal(TrackSectionName, TrackSectionReader.ReadName(buffer, TrackSection.Length));
    }

    [Fact]
    public void ReadName_SkipsABinaryThatIsNotATrackSection()
    {
        Assert.Null(TrackSectionReader.ReadName(SceneryInTrackFolder, SceneryInTrackFolder.Length));
    }

    [Fact]
    public void ReadName_NamesATrackSectionSavedAsXmlByItsDisplayName()
    {
        var data = Encoding.UTF8.GetBytes(BlueprintXml("cTrackSectionBlueprint", "Concrete sleepers"));

        Assert.Equal("Concrete sleepers", TrackSectionReader.ReadName(data, data.Length));
    }

    [Fact]
    public void ReadName_FallsBackToTheBlueprintName()
    {
        var data = Encoding.UTF8.GetBytes(BlueprintXml("cTrackSectionBlueprint", displayName: null));

        Assert.Equal("Internal name", TrackSectionReader.ReadName(data, data.Length));
    }

    [Theory]
    [InlineData("cSceneryBlueprint")]
    [InlineData("cLoftSectionBlueprint")]
    [InlineData("cAnimSignalBlueprint")]
    public void ReadName_SkipsBlueprintsSavedAsXmlThatAreNotTrack(string blueprintType)
    {
        var data = Encoding.UTF8.GetBytes(BlueprintXml(blueprintType, "Buffer stop"));

        Assert.Null(TrackSectionReader.ReadName(data, data.Length));
    }

    [Fact]
    public void ReadProductTracks_FindsLooseTrackSectionsWithoutACrossSectionBesideThem()
    {
        // As left by a track pack that repoints a route's blueprints at its own cross-sections.
        CreateFile("RailNetwork/Track/track01_conc.bin", TrackSection);
        CreateFile("RailNetwork/Track/gravel_mask.bin", SceneryInTrackFolder);
        CreateFile("RailNetwork/Signals/Home.bin", Encoding.ASCII.GetBytes(SignalText));

        var track = Assert.Single(ReadProductTracks("DTG").Tracks);

        Assert.Equal(TrackSectionName, track.Name);
        Assert.Equal(@"RailNetwork\Track\track01_conc.xml", track.Blueprint.BlueprintId);
        Assert.Equal(_product.Name, track.Blueprint.BlueprintSetIdProduct);
    }

    [Fact]
    public void ReadProductTracks_KeepsBinInFolderNamesAndMatchesExtensionsInAnyCase()
    {
        CreateFile("Track/old.binaries/Timber.BIN", TrackSection);

        var track = Assert.Single(ReadProductTracks().Tracks);

        Assert.Equal(@"Track\old.binaries\Timber.xml", track.Blueprint.BlueprintId);
    }

    [Fact]
    public void ReadProductTracks_ReadsTopLevelAndNestedArchives()
    {
        CreateArchive("Main.ap",
            ("RailNetwork/Track/Timber.bin", TrackSection),
            ("RailNetwork/Track/Buffer.bin", SceneryInTrackFolder),
            ("Scenery/Tree.bin", TrackSection));
        CreateArchive("RailNetwork/Track/Extra.ap", ("Slab/Slab.bin", TrackSection));
        CreateArchive("RailNetwork/Track/Full.ap", ("RailNetwork/Track/Ballast/Ballast.bin", TrackSection));

        var blueprints = ReadProductTracks()
            .Tracks
            .Select(track => track.Blueprint.BlueprintId)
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
    public void ReadProductTracks_SkipsArchivesThatCannotBeRead()
    {
        CreateFile("Broken.ap", "not a zip"u8.ToArray());
        CreateArchive("Main.ap", ("Track/Timber.bin", TrackSection));

        var track = Assert.Single(ReadProductTracks().Tracks);

        Assert.Equal(@"Track\Timber.xml", track.Blueprint.BlueprintId);
    }

    [Fact]
    public void ReadProductTracks_PrefersALooseFileToAnArchivedCopyInAnyCase()
    {
        CreateFile("RailNetwork/Track/Timber.bin", TrackXml("Loose timber"));
        CreateArchive("Main.ap", ("railnetwork/track/TIMBER.bin", TrackXml("Archived timber")));

        var track = Assert.Single(ReadProductTracks().Tracks);

        Assert.Equal("Loose timber", track.Name);
    }

    [Fact]
    public void ReadProductTracks_CountsTrackSectionsThatCannotBeReadAndListsTheRest()
    {
        CreateFile("RailNetwork/Track/Broken.bin", Encoding.ASCII.GetBytes(TrackSectionText));
        CreateFile("RailNetwork/Track/Timber.bin", TrackSection);

        var tracks = ReadProductTracks();

        Assert.Equal(1, tracks.UnreadableCount);
        Assert.Equal(TrackSectionName, Assert.Single(tracks.Tracks).Name);
    }

    [Fact]
    public void ReadProductTracks_SortsByName()
    {
        CreateFile("RailNetwork/Track/B.bin", TrackXml("Slab"));
        CreateFile("RailNetwork/Track/A.bin", TrackXml("Timber"));
        CreateArchive("Main.ap", ("RailNetwork/Track/C.bin", TrackXml("Ballast")));

        var names = ReadProductTracks().Tracks.Select(track => track.Name);

        Assert.Equal(["Ballast", "Slab", "Timber"], names);
    }

    [Fact]
    public void ReadProductTracks_StopsWhenCancelled()
    {
        CreateFile("RailNetwork/Track/Timber.bin", TrackSection);

        Assert.Throws<OperationCanceledException>(
            () => TrackService.ReadProductTracks("Kuju", _product, new CancellationToken(canceled: true)));
    }

    [Theory]
    [InlineData(TrackSectionText, true)]
    [InlineData(SceneryText, false)]
    [InlineData(SignalText, false)]
    [InlineData("", false)]
    public void IsTrackSectionBinary_LooksForTheTrackSectionClass(string content, bool expected)
    {
        Assert.Equal(expected, TrackService.IsTrackSectionBinary(Encoding.ASCII.GetBytes(content)));
    }

    // As the dialog read sections before: each section's BlueprintID element and the first values beneath it.
    private static Dictionary<Blueprint, int> ReadSectionsFromConvertedXml(string name)
    {
        using var xml = new MemoryStream(GetResourceBytes(name));
        var document = XmlDocuments.Parse(xml);

        return document
            .QuerySelectorAll("Network-cSectionGenericProperties BlueprintID")
            .Select(element => Blueprint(
                element.SelectTextContent("Provider"),
                element.SelectTextContent("Product"),
                element.SelectTextContent("BlueprintID")))
            .Where(blueprint => !string.IsNullOrEmpty(blueprint.BlueprintId))
            .CountBy(blueprint => blueprint)
            .ToDictionary();
    }

    private ProductTracks ReadProductTracks(string provider = "Kuju")
    {
        return TrackService.ReadProductTracks(provider, _product, CancellationToken.None);
    }

    private static Blueprint Blueprint(string provider, string product, string blueprintId)
    {
        return new Blueprint
        {
            BlueprintSetIdProvider = provider,
            BlueprintSetIdProduct = product,
            BlueprintId = blueprintId,
        };
    }

    private void CreateFile(string relativePath, byte[] content)
    {
        var path = Path.Join(_product.FullName, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    private void CreateArchive(string relativePath, params (string Name, byte[] Content)[] entries)
    {
        var path = Path.Join(_product.FullName, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);

        foreach (var (name, content) in entries)
        {
            using var stream = archive.CreateEntry(name).Open();

            stream.Write(content);
        }
    }

    // Some blueprints are saved as XML text under a .bin name, which lets a test give each one its own name.
    private static byte[] TrackXml(string displayName)
    {
        return Encoding.UTF8.GetBytes(BlueprintXml("cTrackSectionBlueprint", displayName));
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

    private static byte[] GetResourceBytes(string name)
    {
        var assembly = typeof(TrackServiceTests).Assembly;
        using var resource = assembly.GetManifestResourceStream($"RailworksForge.Core.Tests.Resources.{name}");
        using var output = new MemoryStream();

        resource!.CopyTo(output);

        return output.ToArray();
    }
}
