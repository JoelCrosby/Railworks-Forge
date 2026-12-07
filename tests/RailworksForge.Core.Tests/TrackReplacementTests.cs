using System.IO.Compression;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Serialization;
using RailworksForge.Core.Tests.Support;

namespace RailworksForge.Core.Tests;

// serz64.exe is stood in for by a converter that reads binaries with the internal reader and passes XML through as
// the "binary", so the written Tracks.bin shows which XML it was made from. The override is process-wide.
[Collection(nameof(GameDirectoryServiceTests))]
public sealed class TrackReplacementTests : IDisposable
{
    private const string PropertiesXml = """
        <?xml version="1.0" encoding="utf-8"?>
        <cRouteProperties xmlns:d="http://www.kuju.com/TnT/2003/Delta" d:version="1.0">
            <ID><cGUID><DevString d:type="cDeltaString">route</DevString></cGUID></ID>
            <DisplayName>
                <Localisation-cUserLocalisedString>
                    <English d:type="cDeltaString">Tirol Austria</English>
                    <Other/>
                    <Key d:type="cDeltaString">851655f5-aec6-4434-bdee-00e7bdafc9e2</Key>
                </Localisation-cUserLocalisedString>
            </DisplayName>
        </cRouteProperties>
        """;

    private static readonly byte[] TracksBinary = TestResources.ReadBytes("RouteTracks.bin");

    private readonly DirectoryInfo _game = Directory.CreateTempSubdirectory("railworks-game-");
    private readonly TrackService _tracks = new();
    private readonly string _runId = Guid.NewGuid().ToString("N");
    private TimeSpan _conversionDelay = TimeSpan.Zero;
    private int _conversionsRunning;
    private int _mostConversionsAtOnce;

    public TrackReplacementTests()
    {
        Paths.OverrideGameDirectory(_game.FullName);
        Serz.NativeConverterOverride = Convert;
    }

    public void Dispose()
    {
        Serz.NativeConverterOverride = null;
        Paths.OverrideGameDirectory(string.Empty);
        _game.Delete(recursive: true);

        // Converting the tracks caches their XML in the app's own cache, under each route's folder.
        foreach (var cached in Directory.EnumerateDirectories(CachedRoutesDirectory(), $"*-{_runId}"))
        {
            Directory.Delete(cached, recursive: true);
        }

        TestFiles.DeleteEmptyCacheFolders();
    }

    [Fact]
    public async Task ReplaceTracks_OnTwoRoutesAtOnce_WritesEachRoutesOwnTracks()
    {
        var first = CreateLooseRoute("first");
        var second = CreateLooseRoute("second");
        var target = (await first.GetTrackBlueprints())[0].Blueprint;
        _conversionDelay = TimeSpan.FromMilliseconds(200);

        await Task.WhenAll(
            _tracks.ReplaceTracks(first, Replace(target, "FirstReplacement.xml")),
            _tracks.ReplaceTracks(second, Replace(target, "SecondReplacement.xml")));

        var firstTracks = await File.ReadAllTextAsync(first.TracksBinaryPath);
        var secondTracks = await File.ReadAllTextAsync(second.TracksBinaryPath);

        Assert.Equal(2, _mostConversionsAtOnce);
        Assert.Contains("FirstReplacement.xml", firstTracks);
        Assert.DoesNotContain("SecondReplacement.xml", firstTracks);
        Assert.Contains("SecondReplacement.xml", secondTracks);
        Assert.DoesNotContain("FirstReplacement.xml", secondTracks);
    }

    [Fact]
    public async Task ReplaceTracks_LeavesNoStagingFilesInTheRoute()
    {
        var route = CreateLooseRoute("route");
        var target = (await route.GetTrackBlueprints())[0].Blueprint;

        await _tracks.ReplaceTracks(route, Replace(target, "Replacement.xml"));

        var files = Directory
            .EnumerateFiles(route.DirectoryPath, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(route.DirectoryPath, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);

        Assert.Equal(["Networks/Tracks.bin", "RouteProperties.xml"], files);
    }

    [Fact]
    public async Task ReplaceTracks_WhenTheConversionFails_LeavesTheRouteUntouched()
    {
        var route = CreateLooseRoute("route");
        var target = (await route.GetTrackBlueprints())[0].Blueprint;
        Serz.NativeConverterOverride = (input, output, token) => IsBinary(input)
            ? Convert(input, output, token)
            : throw new InvalidOperationException("serz failed");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _tracks.ReplaceTracks(route, Replace(target, "Replacement.xml")));

        Assert.Equal(TracksBinary, await File.ReadAllBytesAsync(route.TracksBinaryPath));
        Assert.Equal(PropertiesXml, await File.ReadAllTextAsync(route.LoosePropertiesPath));
    }

    [Fact]
    public async Task ReplaceTracks_OnAPackedRoute_CanBeUndoneFromItsBackup()
    {
        var route = CreatePackedRoute("packed");
        var routes = new RouteService();
        var target = (await route.GetTrackBlueprints())[0].Blueprint;

        await _tracks.ReplaceTracks(route, Replace(target, "Replacement.xml"));

        var backup = Assert.Single(BackupFiles.List(route.BackupDirectory));

        Assert.Equal(["Networks/Tracks.bin", "RouteProperties.xml"], backup.Files.Order(StringComparer.Ordinal));
        Assert.Contains("Replacement.xml", await File.ReadAllTextAsync(route.TracksBinaryPath));

        await routes.RestoreBackup(route, backup, CancellationToken.None);

        Assert.Equal(TracksBinary, await File.ReadAllBytesAsync(route.TracksBinaryPath));
        Assert.Equal(PropertiesXml, await File.ReadAllTextAsync(route.LoosePropertiesPath));
    }

    private async Task Convert(string inputPath, string outputPath, CancellationToken token)
    {
        if (IsBinary(inputPath))
        {
            SerzInternal.Convert(inputPath, outputPath, token);

            return;
        }

        var running = Interlocked.Increment(ref _conversionsRunning);
        InterlockedMax(ref _mostConversionsAtOnce, running);

        try
        {
            await Task.Delay(_conversionDelay, token);

            File.Copy(inputPath, outputPath, overwrite: true);
        }
        finally
        {
            Interlocked.Decrement(ref _conversionsRunning);
        }
    }

    private static void InterlockedMax(ref int target, int value)
    {
        var current = Volatile.Read(ref target);

        while (value > current)
        {
            var observed = Interlocked.CompareExchange(ref target, value, current);

            if (observed == current)
            {
                return;
            }

            current = observed;
        }
    }

    private static bool IsBinary(string path)
    {
        return path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase);
    }

    private static ReplaceTracksRequest Replace(Blueprint target, string replacementId)
    {
        var replacement = new Blueprint
        {
            BlueprintSetIdProvider = "Forge",
            BlueprintSetIdProduct = "Tests",
            BlueprintId = $@"RailNetwork\Track\{replacementId}",
        };

        return new ReplaceTracksRequest
        {
            Replacements = [new TrackReplacement { Blueprint = target, ReplacementBlueprint = replacement }],
        };
    }

    private Route CreateLooseRoute(string id)
    {
        var directory = RouteDirectory(id);

        Directory.CreateDirectory(Path.Join(directory, "Networks"));
        File.WriteAllBytes(Path.Join(directory, "Networks", "Tracks.bin"), TracksBinary);
        File.WriteAllText(Path.Join(directory, "RouteProperties.xml"), PropertiesXml);

        return CreateRoute(id, Path.Join(directory, "RouteProperties.xml"), PackagingType.Unpacked);
    }

    private Route CreatePackedRoute(string id)
    {
        var directory = RouteDirectory(id);
        var archivePath = Path.Join(directory, "MainContent.ap");

        Directory.CreateDirectory(directory);

        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            TestFiles.WriteEntry(archive, "RouteProperties.xml", PropertiesXml);
            TestFiles.WriteEntry(archive, "Networks/Tracks.bin", TracksBinary);
        }

        return CreateRoute(id, archivePath, PackagingType.Packed);
    }

    private Route CreateRoute(string id, string propertiesPath, PackagingType packaging)
    {
        return new Route
        {
            Id = id,
            Name = id,
            RoutePropertiesPath = propertiesPath,
            DirectoryPath = RouteDirectory(id),
            PackagingType = packaging,
            BackupDirectory = Path.Join(_game.FullName, "backups", id),
        };
    }

    private string RouteDirectory(string name)
    {
        return Path.Join(_game.FullName, "Content", "Routes", $"{name}-{_runId}");
    }

    private static string CachedRoutesDirectory()
    {
        var directory = Path.Join(Paths.CacheOutputPath, "Content", "Routes");

        Directory.CreateDirectory(directory);

        return directory;
    }
}
