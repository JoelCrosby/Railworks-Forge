using System.Buffers;
using System.IO.Compression;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Serialization;

using Serilog;

namespace RailworksForge.Core.Routes;

public class TrackService : ITrackService
{
    private const int MaxParallelReads = 4;

    private static readonly string[] TrackFolders = ["RailNetwork", "Track"];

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

        // Checked before anything is written, so a refused save doesn't leave Tracks.bin updated on its own.
        XmlParser.ThrowIfMalformed(propertiesDocument);

        var updatedDocument = UpdateTracks(document, request);
        var updatedPropertiesDocument = UpdateProperties(propertiesDocument, request);

        route.CreateBackup(BackupReason.TrackReplacement);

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
        var binaryDestination = route.TracksBinaryPath;
        var destinationDirectory = Path.GetDirectoryName(binaryDestination)!;

        Directory.CreateDirectory(destinationDirectory);

        Paths.ClearReadOnly(binaryDestination);
        File.Copy(output.OutputPath, binaryDestination, true);
    }

    public async Task<List<TrackBlueprint>> GetRouteTrackBlueprints(
        Route route,
        IProgress<RouteTrackProgress> progress,
        CancellationToken cancellationToken)
    {
        var networkProgress = new RouteTrackProgress { Stage = RouteTrackStage.ReadingNetwork, Completed = 0, Total = 0 };

        progress.ReportUnlessCancelled(networkProgress, cancellationToken);

        var blueprints = await route.GetTrackBlueprints();
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = MaxParallelReads,
        };
        var readCount = 0;
        var lastPercentage = -1;

        ReportNamesRead(0);

        await Task.Run(() => Parallel.ForEach(blueprints, options, track =>
        {
            ReadRouteTrack(track);

            var count = Interlocked.Increment(ref readCount);

            if (PercentageGate.TryAdvance(ref lastPercentage, count, blueprints.Count, out _))
            {
                ReportNamesRead(count);
            }
        }), cancellationToken);

        return blueprints;

        void ReportNamesRead(int count)
        {
            var update = new RouteTrackProgress
            {
                Stage = RouteTrackStage.ReadingNames,
                Completed = count,
                Total = blueprints.Count,
            };

            progress.ReportUnlessCancelled(update, cancellationToken);
        }
    }

    private static void ReadRouteTrack(TrackBlueprint track)
    {
        track.IsInstalled = track.Blueprint.AcquisitionState is AcquisitionState.Found;

        if (track.IsInstalled is false)
        {
            return;
        }

        try
        {
            var data = track.Blueprint.ReadBinary();

            if (data is not null && TrackSectionReader.ReadName(data, data.Length) is { Length: > 0 } name)
            {
                track.DisplayName = name;
            }
        }
        catch (Exception exception)
        {
            Log.Warning(exception, "could not read the name of track blueprint {Blueprint}", track.Blueprint.BlueprintId);
        }
    }

    public List<string> GetProviders()
    {
        return Paths.GetAssetProviders().ConvertAll(provider => provider.Name);
    }

    public List<string> GetProducts(string provider)
    {
        return Paths.GetAssetProviderProducts(provider).ConvertAll(product => product.Name);
    }

    public Task<ProductTracks> GetTracks(string providerName, string productName, CancellationToken cancellationToken)
    {
        var product = new DirectoryInfo(Path.Join(Paths.GetAssetsDirectory(), providerName, productName));

        return Task.Run(() => ReadProductTracks(providerName, product, cancellationToken), cancellationToken);
    }

    // Loose files are read first, since a loose file is what the game loads over an archived copy of the same
    // blueprint.
    internal static ProductTracks ReadProductTracks(string providerName, DirectoryInfo product, CancellationToken cancellationToken)
    {
        var scan = new ProductTrackScan(providerName, product, cancellationToken);

        scan.AddLooseTracks();
        scan.AddArchivedTracks();

        return scan.ToResult();
    }

    // Track blueprints are the binaries under the track folders whose class is a track section. Their cross-section
    // may live in another product (a track pack can repoint a route's blueprints at its own), so nearby files say
    // nothing. Serz binaries keep class names as plain text, so the bytes are checked before anything is parsed.
    internal static bool IsTrackSectionBinary(ReadOnlySpan<byte> content)
    {
        return content.IndexOf(TrackSectionClass) >= 0;
    }

    private static int CompareTracks(Track left, Track right)
    {
        var byName = string.Compare(left.Name, right.Name, StringComparison.CurrentCultureIgnoreCase);

        return byName != 0 ? byName : string.CompareOrdinal(left.Blueprint.BlueprintId, right.Blueprint.BlueprintId);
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

    // Reads each blueprint's name from the bytes it is recognised by, loose or archived, without converting it or
    // writing anything to the cache.
    private sealed class ProductTrackScan(string providerName, DirectoryInfo product, CancellationToken cancellationToken)
    {
        private readonly Dictionary<Blueprint, Track> _tracks = new (BlueprintComparer.IgnoreCase);

        private int _unreadable;

        public ProductTracks ToResult()
        {
            var sorted = _tracks.Values.ToList();

            sorted.Sort(CompareTracks);

            return new ProductTracks(sorted, _unreadable);
        }

        public void AddLooseTracks()
        {
            foreach (var folder in TrackFolders)
            {
                var directory = Paths.GetActualPathFromInsensitive(Path.Join(product.FullName, folder));

                if (directory is null)
                {
                    continue;
                }

                foreach (var path in Directory.EnumerateFiles(directory, "*.bin", Paths.AccessibleEntriesRecursive))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var blueprint = CreateBlueprint(Path.GetRelativePath(product.FullName, path));

                    if (_tracks.ContainsKey(blueprint))
                    {
                        continue;
                    }

                    try
                    {
                        AddLooseTrack(blueprint, path);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        Log.Warning(exception, "skipping blueprint {Path} that could not be read", path);
                    }
                }
            }
        }

        public void AddArchivedTracks()
        {
            if (product.Exists is false)
            {
                return;
            }

            foreach (var archive in Paths.EnumerateArchives(product.FullName, recursive: true))
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    AddArchive(archive);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    Log.Warning(exception, "skipping archive {Archive} that could not be read", archive);
                }
            }
        }

        private void AddLooseTrack(Blueprint blueprint, string path)
        {
            using var handle = File.OpenHandle(path);

            var length = RandomAccess.GetLength(handle);

            if (length > MaxBlueprintBytes)
            {
                return;
            }

            var buffer = ArrayPool<byte>.Shared.Rent((int) length);

            try
            {
                var read = RandomAccess.Read(handle, buffer.AsSpan(0, (int) length), 0);

                Add(blueprint, buffer, read);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        // Reads an archive once. Entries are normally relative to the archive's own folder, but a nested archive may
        // still store the full product-relative path.
        private void AddArchive(string archivePath)
        {
            var archiveDirectory = Path.GetDirectoryName(archivePath) ?? product.FullName;
            var relativeDirectory = Path.GetRelativePath(product.FullName, archiveDirectory).Replace('\\', '/');
            var prefix = relativeDirectory is "." ? string.Empty : relativeDirectory + "/";

            using var archive = ZipFile.OpenRead(archivePath);

            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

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

                var blueprint = CreateBlueprint(productPath);

                if (_tracks.ContainsKey(blueprint))
                {
                    continue;
                }

                // A damaged entry is counted like any unreadable blueprint, rather than ending the archive's scan.
                try
                {
                    AddArchivedTrack(blueprint, entry);
                }
                catch (InvalidDataException exception)
                {
                    Log.Warning(exception, "skipping archived blueprint {Blueprint} that could not be read", blueprint.BlueprintId);
                    _unreadable++;
                }
            }
        }

        private void AddArchivedTrack(Blueprint blueprint, ZipArchiveEntry entry)
        {
            var length = (int) entry.Length;
            var buffer = ArrayPool<byte>.Shared.Rent(length);

            try
            {
                using var stream = entry.Open();

                var read = stream.ReadAtLeast(buffer.AsSpan(0, length), length, throwOnEndOfStream: false);

                Add(blueprint, buffer, read);
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }
        }

        private void Add(Blueprint blueprint, byte[] buffer, int length)
        {
            if (IsTrackSectionBinary(buffer.AsSpan(0, length)) is false)
            {
                return;
            }

            try
            {
                if (TrackSectionReader.ReadName(buffer, length) is {} name)
                {
                    _tracks.Add(blueprint, new Track { Blueprint = blueprint, Name = name });
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One unreadable blueprint should not hide the rest of the product's tracks.
                Log.Warning(exception, "skipping track blueprint {Blueprint} that could not be read", blueprint.BlueprintId);
                _unreadable++;
            }
        }

        private Blueprint CreateBlueprint(string productRelativeBinaryPath)
        {
            return new Blueprint
            {
                BlueprintId = ToBlueprintId(productRelativeBinaryPath),
                BlueprintSetIdProduct = product.Name,
                BlueprintSetIdProvider = providerName,
            };
        }
    }
}
