using System.Buffers;
using System.Collections.Concurrent;
using System.IO.Compression;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Serialization;

using Serilog;

namespace RailworksForge.Core.Routes;

public class TrackService : ITrackService
{
    private const int MaxParallelConversions = 4;

    private static readonly string[] TrackFolders = ["RailNetwork", "Track"];

    private static readonly EnumerationOptions RecursiveInsensitive = new ()
    {
        MatchCasing = MatchCasing.CaseInsensitive,
        RecurseSubdirectories = true,
    };

    // Track blueprints are a few kilobytes; anything far larger is not one, and is not worth reading.
    private const int MaxBlueprintBytes = 4 * 1024 * 1024;

    private static ReadOnlySpan<byte> TrackSectionClass => "cTrackSectionBlueprint"u8;

    public async Task ReplaceTracks(Route route, ReplaceTracksRequest request)
    {
        var document = await route.GetTrackDocument();
        var propertiesDocument = await route.GetRoutePropertiesDocument();

        if (document is null)
        {
            throw new Exception("failed to read route tracks document");
        }

        if (propertiesDocument is null)
        {
            throw new Exception("failed to read route properties document");
        }

        var updatedDocument = UpdateTracks(document, request);
        var updatedPropertiesDocument = UpdateProperties(propertiesDocument, request);

        route.CreateBackup();

        await WriteTracksDocument(updatedDocument, route);
        await RouteWriter.WritePropertiesDocument(route, updatedPropertiesDocument);
    }

    private static IDocument UpdateProperties(IDocument document, ReplaceTracksRequest request)
    {
        foreach (var replacement in request.GetSelectedReplacements())
        {
            if (replacement.ReplacementBlueprint is null)
            {
                continue;
            }

            document.UpdateBlueprintSetCollection(replacement.ReplacementBlueprint, "RBlueprintSetPreLoad");
            document.UpdateBlueprintSetCollection(replacement.ReplacementBlueprint, "RequiredSet");
        }

        return document;
    }

    private static IDocument UpdateTracks(IDocument document, ReplaceTracksRequest request)
    {
        var blueprints = document.QuerySelectorAll("Network-cSectionGenericProperties BlueprintID").ToList();

        var replacementMap = request.Replacements
            .Where(r => r.ReplacementBlueprint is not null)
            .ToDictionary(k => k.Blueprint, v => v.ReplacementBlueprint);

        foreach(var element in blueprints)
        {
            var provider = element.SelectTextContent("Provider");
            var product = element.SelectTextContent("Product");
            var blueprintId = element.SelectTextContent("BlueprintID");

            var blueprint = new Blueprint
            {
                BlueprintId = blueprintId,
                BlueprintSetIdProduct = product,
                BlueprintSetIdProvider = provider,
            };

            if (replacementMap.TryGetValue(blueprint, out var replacement) is false)
            {
                continue;
            }

            if (replacement is null)
            {
                continue;
            }

            element.UpdateTextElement("Provider", replacement.BlueprintSetIdProvider);
            element.UpdateTextElement("Product", replacement.BlueprintSetIdProduct);
            element.UpdateTextElement("BlueprintID", replacement.BlueprintId);
        }

        return document;
    }

    private static async Task WriteTracksDocument(IDocument document, Route route)
    {
        Directory.CreateDirectory(Paths.GetCacheFolder());

        var destination = Path.Join(Paths.GetCacheFolder(), "Tracks.bin.xml");

        await document.ToXmlAsync(destination);

        var output = await Serz.Convert(destination, force: true);
        var destinationDirectory = Path.Join(route.DirectoryPath, "Networks");

        Directory.CreateDirectory(destinationDirectory);

        var binaryDestination = Path.Join(destinationDirectory, "Tracks.bin");

        File.Copy(output.OutputPath, binaryDestination, true);
    }

    public async Task<List<TrackBlueprint>> GetRouteTrackBlueprints(Route route)
    {
        var blueprints = await route.GetTrackBlueprints();
        var options = new ParallelOptions { MaxDegreeOfParallelism = MaxParallelConversions };

        await Parallel.ForEachAsync(blueprints, options, async (blueprint, token) =>
        {
            blueprint.IsInstalled = blueprint.Blueprint.AcquisitionState is AcquisitionState.Found;

            if (blueprint.IsInstalled && await ReadTrack(blueprint.Blueprint, token) is { Name.Length: > 0 } track)
            {
                blueprint.DisplayName = track.Name;
            }
        });

        return blueprints;
    }

    public List<string> GetProviders()
    {
        return Paths.GetAssetProviders().ConvertAll(provider => provider.Name);
    }

    public List<string> GetProducts(string provider)
    {
        return Paths.GetAssetProviderProducts(provider).ConvertAll(product => product.Name);
    }

    public async Task<ProductTracks> GetTracks(string providerName, string productName, CancellationToken cancellationToken)
    {
        var product = new DirectoryInfo(Path.Join(Paths.GetAssetsDirectory(), providerName, productName));

        // A loose file is what the game loads over an archived copy of the same blueprint.
        var sources = GetLooseTrackBlueprints(providerName, product);

        foreach (var (blueprint, binaryPath) in GetArchivedTrackBlueprints(providerName, product))
        {
            sources.TryAdd(blueprint, binaryPath);
        }

        var tracks = new ConcurrentBag<Track>();
        var unreadable = 0;
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = MaxParallelConversions,
        };

        await Parallel.ForEachAsync(sources, options, async (source, token) =>
        {
            try
            {
                if (await ReadTrack(source.Key, source.Value, token) is {} track)
                {
                    tracks.Add(track);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One unreadable blueprint should not hide the rest of the product's tracks.
                Log.Warning(exception, "skipping track blueprint {Blueprint} that could not be read", source.Key.BlueprintId);
                Interlocked.Increment(ref unreadable);
            }
        });

        var sorted = tracks.ToList();

        sorted.Sort(CompareTracks);

        return new ProductTracks(sorted, unreadable);
    }

    private static async Task<Track?> ReadTrack(Blueprint blueprint, string binaryPath, CancellationToken cancellationToken)
    {
        var converted = await Serz.Convert(binaryPath, cancellationToken);

        await using var file = File.OpenRead(converted.OutputPath);
        using var document = await XmlParser.ParseDocumentAsync(file, cancellationToken);

        return ReadTrack(blueprint, document);
    }

    private static async Task<Track?> ReadTrack(Blueprint blueprint, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using var document = await blueprint.GetXmlDocument();

            return ReadTrack(blueprint, document);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.Warning(exception, "could not read the name of track blueprint {Blueprint}", blueprint.BlueprintId);

            return null;
        }
    }

    // Track folders also hold scenery, loft and signal blueprints, which cannot be laid as track.
    internal static Track? ReadTrack(Blueprint blueprint, IDocument document)
    {
        if (document.QuerySelector("cTrackSectionBlueprint") is not {} trackSection)
        {
            return null;
        }

        var displayName = trackSection.SelectLocalisedStringContent("DisplayName");

        return new Track
        {
            Blueprint = blueprint,
            Name = string.IsNullOrEmpty(displayName) ? document.SelectTextContent("Name") : displayName,
        };
    }

    private static int CompareTracks(Track left, Track right)
    {
        var byName = string.Compare(left.Name, right.Name, StringComparison.CurrentCultureIgnoreCase);

        return byName != 0 ? byName : string.CompareOrdinal(left.Blueprint.BlueprintId, right.Blueprint.BlueprintId);
    }

    // Maps each loose track blueprint to its binary.
    internal static Dictionary<Blueprint, string> GetLooseTrackBlueprints(string providerName, DirectoryInfo product)
    {
        var blueprints = new Dictionary<Blueprint, string>(BlueprintComparer.IgnoreCase);

        foreach (var folder in TrackFolders)
        {
            var directory = Paths.GetActualPathFromInsensitive(Path.Join(product.FullName, folder));

            if (directory is null)
            {
                continue;
            }

            foreach (var path in Directory.EnumerateFiles(directory, "*.bin", RecursiveInsensitive))
            {
                if (IsLooseTrackSection(path) is false)
                {
                    continue;
                }

                var blueprint = new Blueprint
                {
                    BlueprintId = ToBlueprintId(Path.GetRelativePath(product.FullName, path)),
                    BlueprintSetIdProduct = product.Name,
                    BlueprintSetIdProvider = providerName,
                };

                blueprints.TryAdd(blueprint, path);
            }
        }

        return blueprints;
    }

    // Maps each archived track blueprint to a copy in the cache, saved from the bytes already read to recognise it,
    // so reading its name does not search the product's archives again.
    internal static Dictionary<Blueprint, string> GetArchivedTrackBlueprints(string providerName, DirectoryInfo product)
    {
        var blueprints = new Dictionary<Blueprint, string>(BlueprintComparer.IgnoreCase);

        if (product.Exists is false)
        {
            return blueprints;
        }

        foreach (var archive in Directory.EnumerateFiles(product.FullName, "*.ap", RecursiveInsensitive))
        {
            try
            {
                AddArchivedTrackSections(blueprints, providerName, product, archive);
            }
            catch (Exception exception)
            {
                Log.Warning(exception, "skipping archive {Archive} that could not be read", archive);
            }
        }

        return blueprints;
    }

    // Track blueprints are the binaries under the track folders whose class is a track section. Their cross-section
    // may live in another product (a track pack can repoint a route's blueprints at its own), so nearby files say
    // nothing. Serz binaries keep class names as plain text, so the bytes are checked without converting the file.
    internal static bool IsTrackSectionBinary(ReadOnlySpan<byte> content)
    {
        return content.IndexOf(TrackSectionClass) >= 0;
    }

    private static bool IsLooseTrackSection(string path)
    {
        try
        {
            using var handle = File.OpenHandle(path);

            var length = RandomAccess.GetLength(handle);

            if (length > MaxBlueprintBytes)
            {
                return false;
            }

            var buffer = ArrayPool<byte>.Shared.Rent((int) length);

            try
            {
                var read = RandomAccess.Read(handle, buffer.AsSpan(0, (int) length), 0);

                return IsTrackSectionBinary(buffer.AsSpan(0, read));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Log.Warning(exception, "skipping blueprint {Path} that could not be read", path);

            return false;
        }
    }

    // Reads an archive once. Entries are normally relative to the archive's own folder, but a nested archive may
    // still store the full product-relative path.
    private static void AddArchivedTrackSections(
        Dictionary<Blueprint, string> blueprints,
        string providerName,
        DirectoryInfo product,
        string archivePath)
    {
        var archiveDirectory = Path.GetDirectoryName(archivePath) ?? product.FullName;
        var relativeDirectory = Path.GetRelativePath(product.FullName, archiveDirectory).Replace('\\', '/');
        var prefix = relativeDirectory is "." ? string.Empty : relativeDirectory + "/";

        using var archive = ZipFile.OpenRead(archivePath);

        foreach (var entry in archive.Entries)
        {
            var isCandidate = entry.FullName.EndsWith(".bin", StringComparison.OrdinalIgnoreCase)
                && entry.Length <= MaxBlueprintBytes;

            if (isCandidate is false)
            {
                continue;
            }

            var unixEntry = entry.FullName.Replace('\\', '/');
            var isProductRelative = prefix.Length == 0 || unixEntry.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
            var productPath = isProductRelative ? unixEntry : prefix + unixEntry;

            if (IsInTrackFolder(productPath) is false)
            {
                continue;
            }

            var blueprint = new Blueprint
            {
                BlueprintId = ToBlueprintId(productPath),
                BlueprintSetIdProduct = product.Name,
                BlueprintSetIdProvider = providerName,
            };

            if (blueprints.ContainsKey(blueprint) is false && SaveIfTrackSection(entry, blueprint.ArchivedBinaryCachePath))
            {
                blueprints.Add(blueprint, blueprint.ArchivedBinaryCachePath);
            }
        }
    }

    private static bool SaveIfTrackSection(ZipArchiveEntry entry, string destination)
    {
        var length = (int) entry.Length;
        var buffer = ArrayPool<byte>.Shared.Rent(length);

        try
        {
            using var stream = entry.Open();

            var read = stream.ReadAtLeast(buffer.AsSpan(0, length), length, throwOnEndOfStream: false);
            var content = buffer.AsSpan(0, read);

            if (IsTrackSectionBinary(content) is false)
            {
                return false;
            }

            Archives.WriteExtractedEntry(entry, content, destination);

            return true;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static string ToBlueprintId(string productRelativeBinaryPath)
    {
        return Path.ChangeExtension(productRelativeBinaryPath, ".xml").Replace('/', '\\');
    }

    private static bool IsInTrackFolder(string productPath)
    {
        foreach (var folder in TrackFolders)
        {
            var isInFolder = productPath.Length > folder.Length
                && productPath[folder.Length] == '/'
                && productPath.StartsWith(folder, StringComparison.OrdinalIgnoreCase);

            if (isInFolder)
            {
                return true;
            }
        }

        return false;
    }
}
