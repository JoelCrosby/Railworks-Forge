using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Serialization;

namespace RailworksForge.Core.Routes;

[DebuggerDisplay("{Name}")]
public record Route
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string RoutePropertiesPath { get; init; }

    public required string DirectoryPath { get; init; }

    public required PackagingType PackagingType { get; init; }

    public ulong WorkshopId { get; init; }

    // Both may differ in case from the expected names on disk, and track edits must replace the existing Tracks.bin.
    public string MainContentArchivePath => Paths.GetWritePath(Path.Join(DirectoryPath, "MainContent.ap"));

    public string TracksBinaryPath => Paths.GetWritePath(Path.Join(DirectoryPath, "Networks", "Tracks.bin"));

    public string LooseImagePath => Paths.GetWritePath(Path.Join(DirectoryPath, "RouteInformation", "Image.png"));

    // A loose file already on disk may differ in case from the expected name, and edits must replace that copy.
    public string LoosePropertiesPath
    {
        get
        {
            var expectedPath = Path.Join(DirectoryPath, "RouteProperties.xml");

            return Paths.GetActualPathFromInsensitive(expectedPath) ?? expectedPath;
        }
    }

    public string BackupDirectory
    {
        get => field ?? Path.Join(Paths.GetConfigurationFolder(), "backups", "routes", Id);
        init;
    }

    public virtual bool Equals(Route? other)
    {
        if (other is null) return false;

        return Id == other.Id;
    }

    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }

    // Loose scenarios already on disk may hold the user's edits, so only the missing files are extracted.
    public void ExtractScenarios()
    {
        var archives = Paths.EnumerateArchives(DirectoryPath);

        foreach (var archive in archives)
        {
            Archives.ExtractDirectory(archive, "Scenarios", overwrite: false);
        }
    }

    // Only the files a track replacement rewrites; anything not loose is still intact inside the route archives.
    public void CreateBackup()
    {
        WriteBackup([TracksBinaryPath, LoosePropertiesPath]);
    }

    internal void CreateImageBackup()
    {
        WriteBackup([LooseImagePath]);
    }

    private void WriteBackup(string[] candidatePaths)
    {
        var loosePaths = candidatePaths.Where(File.Exists).ToList();

        if (loosePaths.Count is 0)
        {
            return;
        }

        Directory.CreateDirectory(BackupDirectory);

        var backupPath = Path.Join(BackupDirectory, Utilities.GetBackupArchiveName());

        using var archive = ZipFile.Open(backupPath, ZipArchiveMode.Create);

        foreach (var path in loosePaths)
        {
            var entryName = Path.GetRelativePath(DirectoryPath, path).Replace('\\', '/');

            archive.CreateEntryFromFile(path, entryName);
        }
    }

    // Read straight from the binary rather than converting it to XML: a route's track network can be millions of
    // nodes, and converting and parsing it takes seconds and hundreds of megabytes for a few strings.
    public async Task<List<TrackBlueprint>> GetTrackBlueprints(CancellationToken cancellationToken = default)
    {
        var data = await ReadTracksBinary(cancellationToken);

        if (data is null)
        {
            throw new Exception("could not read route tracks file");
        }

        return ReadTrackBlueprints(RouteTrackReader.Enumerate(data));
    }

    // A loose Tracks.bin is what the game loads over the one in the route's archive.
    private async Task<byte[]?> ReadTracksBinary(CancellationToken cancellationToken)
    {
        if (Paths.GetActualPathFromInsensitive(TracksBinaryPath) is {} path)
        {
            return await File.ReadAllBytesAsync(path, cancellationToken);
        }

        return Archives.ReadFileBytes(MainContentArchivePath, "Networks/Tracks.bin");
    }

    // Grouped by provider and product as well as path, since different products commonly ship the same path.
    internal static List<TrackBlueprint> ReadTrackBlueprints(IEnumerable<Blueprint> placements)
    {
        var blueprints = new Dictionary<Blueprint, TrackBlueprint>();

        foreach (var blueprint in placements)
        {
            ref var track = ref CollectionsMarshal.GetValueRefOrAddDefault(blueprints, blueprint, out var exists);

            if (exists)
            {
                track!.Add();
            }
            else
            {
                track = new TrackBlueprint(blueprint);
            }
        }

        return [.. blueprints.Values];
    }

    public async Task<IDocument?> GetTrackDocument()
    {
        var path = TracksBinaryPath;

        if (Paths.Exists(path))
        {
            // Serz's cache is keyed on the binary's write time, so a rewritten Tracks.bin is always converted again.
            var output = await Serz.Convert(path);

            return await ParseXmlFile(output.OutputPath);
        }

        var archivePath = MainContentArchivePath;
        var destination = Paths.GetAssetCachePath(path, false);

        Archives.ExtractFileContentFromPath(archivePath, "Networks/Tracks.bin", destination);

        var compressedOutput = await Serz.Convert(destination);

        if (Paths.Exists(compressedOutput.OutputPath))
        {
            return await ParseXmlFile(compressedOutput.OutputPath);
        }

        return null;
    }

    private static async Task<IDocument> ParseXmlFile(string path)
    {
        await using var file = File.OpenRead(path);

        return await XmlParser.ParseDocumentAsync(file);
    }

    public async Task<IDocument?> GetRoutePropertiesDocument()
    {
        // Track replacement writes a loose RouteProperties.xml beside a packed route's archive, and the game prefers it.
        var loosePropertiesPath = Paths.GetActualPathFromInsensitive(Path.Join(DirectoryPath, "RouteProperties.xml"));

        if (loosePropertiesPath is not null)
        {
            return await ParseEditablePropertiesFile(loosePropertiesPath);
        }

        if (PackagingType is PackagingType.Packed)
        {
            return await GetArchivedPropertiesDocument();
        }

        return await ParseEditablePropertiesFile(RoutePropertiesPath);
    }

    private async Task<IDocument> ParseEditablePropertiesFile(string path)
    {
        var text = await File.ReadAllTextAsync(path);

        return await XmlParser.ParseEditableDocumentAsync(text, $"RouteProperties.xml for {Name}");
    }

    private Task<IDocument> GetArchivedPropertiesDocument()
    {
        using var archive = ZipFile.Open(MainContentArchivePath, ZipArchiveMode.Read);
        var entry = archive.Entries.FirstOrDefault(IsRoutePropertiesEntry);

        if (entry is null)
        {
            throw new Exception("could not find the route properties entry in the archive");
        }

        using var content = entry.Open();
        using var reader = new StreamReader(content);

        var file = reader.ReadToEnd();

        return XmlParser.ParseEditableDocumentAsync(file, $"RouteProperties.xml for {Name}");
    }

    private static bool IsRoutePropertiesEntry(ZipArchiveEntry entry)
    {
        return string.Equals(entry.FullName, "RouteProperties.xml", StringComparison.OrdinalIgnoreCase);
    }
}
