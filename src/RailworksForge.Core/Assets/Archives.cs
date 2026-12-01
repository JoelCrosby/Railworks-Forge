using System.IO.Compression;
using System.Text;

using RailworksForge.Core.Common;
using RailworksForge.Core.Exceptions;
using RailworksForge.Core.Extensions;

using Serilog;

namespace RailworksForge.Core.Assets;

public static class Archives
{
    private static readonly Lock EntryExistsSyncObj = new ();

    // UTF-32 is checked before UTF-16, as its little-endian byte order mark starts with UTF-16's.
    private static readonly Encoding[] ByteOrderMarkedEncodings =
    [
        Encoding.UTF32,
        Encoding.UTF8,
        Encoding.Unicode,
        Encoding.BigEndianUnicode,
    ];

    public static string GetTextFileContentFromPath(string archivePath, string filePath)
    {
        var content = ReadEntry(archivePath, filePath.TrimStart('/'));

        if (content is null)
        {
            ArchiveException.ThrowFileNotFound(archivePath, filePath);
        }

        return DecodeText(content);
    }

    public static string? TryGetTextFileContentFromPath(string archivePath, string filePath)
    {
        var content = ReadEntry(archivePath, filePath.TrimStart('/'));

        return content is null ? null : DecodeText(content);
    }

    public static byte[]? ReadFileBytes(string archivePath, string filePath)
    {
        try
        {
            var normalisedArchivePath = archivePath.NormalisePath();
            var unixFilePath = filePath.Replace('\\', '/');
            var archiveEntryFilepath = unixFilePath.TrimStart('/');
            var normalisedEntryFilepath = archiveEntryFilepath.NormalisePath();
            var isKnownMissing = GetCachedEntries(archivePath, normalisedArchivePath) is {} cachedArchive
                && !cachedArchive.Contains(normalisedEntryFilepath);

            if (isKnownMissing)
            {
                return null;
            }

            var content = ReadEntry(archivePath, archiveEntryFilepath);

            if (content is not null)
            {
                Log.Debug("read {Path} from archive {Archive}", filePath, archivePath.ToRelativeGamePath());
            }

            return content;
        }
        catch
        {
            return null;
        }
    }

    // An archive the fast reader doesn't handle is read with ZipArchive, which supports every zip feature.
    private static byte[]? ReadEntry(string archivePath, string entryName)
    {
        var result = ZipEntryReader.Read(archivePath, entryName, out var content);

        return result is ZipEntryReadResult.Unsupported ? ReadEntryWithZipArchive(archivePath, entryName) : content;
    }

    private static byte[]? ReadEntryWithZipArchive(string archivePath, string entryName)
    {
        using var archive = ZipFile.OpenRead(archivePath);
        var entry = archive.Entries.FirstOrDefault(entry =>
            string.Equals(entry.FullName, entryName, StringComparison.OrdinalIgnoreCase));

        if (entry is null)
        {
            return null;
        }

        using var stream = entry.Open();
        var content = new byte[entry.Length];

        stream.ReadExactly(content);

        return content;
    }

    // Decoded as StreamReader would: by byte order mark when there is one, otherwise as UTF-8.
    private static string DecodeText(ReadOnlySpan<byte> content)
    {
        foreach (var encoding in ByteOrderMarkedEncodings)
        {
            var preamble = encoding.Preamble;

            if (content.StartsWith(preamble))
            {
                return encoding.GetString(content[preamble.Length..]);
            }
        }

        return Encoding.UTF8.GetString(content);
    }

    public static bool ExtractFileContentFromPath(string archivePath, string filePath, string destination)
    {
        using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Read);

        var entryPath = filePath.Replace('\\', '/').TrimStart('/');
        var entry = archive.Entries.FirstOrDefault(entry => string.Equals(entry.FullName, entryPath, StringComparison.OrdinalIgnoreCase));

        if (entry is null)
        {
            return false;
        }

        var destinationDir = Path.GetDirectoryName(destination);

        DirectoryException.ThrowIfNotExists(destinationDir);

        if (IsExtracted(entry, destination))
        {
            return true;
        }

        Directory.CreateDirectory(destinationDir);

        // Extracted beside the destination and moved into place, so a concurrent reader never sees a partial file.
        var temporary = $"{destination}.{Guid.NewGuid():N}.tmp";

        try
        {
            entry.ExtractToFile(temporary, true);
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }

        return true;
    }

    // Saves an entry whose content has already been read, stamped with the entry's time as ExtractToFile does, so
    // later extractions and Serz's cache both see it as current.
    public static void WriteExtractedEntry(ZipArchiveEntry entry, ReadOnlySpan<byte> content, string destination)
    {
        if (IsExtracted(entry, destination))
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        var temporary = $"{destination}.{Guid.NewGuid():N}.tmp";

        try
        {
            using (var file = File.Create(temporary))
            {
                file.Write(content);
            }

            File.SetLastWriteTime(temporary, entry.LastWriteTime.DateTime);
            File.Move(temporary, destination, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    // ExtractToFile stamps the entry's modified time on the file, so a matching size and time means it is current.
    private static bool IsExtracted(ZipArchiveEntry entry, string destination)
    {
        var existing = new FileInfo(destination);

        return existing.Exists
            && existing.Length == entry.Length
            && existing.LastWriteTime == entry.LastWriteTime.DateTime;
    }

    public static List<string> ExtractFilesOfType(string archivePath, string extension)
    {
        return ExtractEntriesToCache(archivePath, entryPath => entryPath.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

    // Extracts into the app's cache rather than beside the archive, so the game's own folders are left untouched.
    // ExtractToFile stamps the entry's modified time on the file, so a matching size and time means it is current.
    public static List<string> ExtractEntriesToCache(string archivePath, Func<string, bool> includeEntry)
    {
        using var archive = ZipFile.OpenRead(archivePath);

        var destinationDir = Paths.GetArchiveCachePath(archivePath);
        var output = new List<string>();

        Directory.CreateDirectory(destinationDir);

        foreach (var entry in archive.Entries)
        {
            var isFile = !entry.FullName.EndsWith('/');

            if (!isFile || !includeEntry(entry.FullName))
            {
                continue;
            }

            var destinationFile = Paths.ResolveWithin(destinationDir, entry.FullName);
            var existing = new FileInfo(destinationFile);
            var isAlreadyExtracted = existing.Exists
                && existing.Length == entry.Length
                && existing.LastWriteTime == entry.LastWriteTime.DateTime;

            if (!isAlreadyExtracted)
            {
                Directory.CreateDirectory(existing.DirectoryName!);
                entry.ExtractToFile(destinationFile, true);
            }

            output.Add(destinationFile);
        }

        return output;
    }

    public static void ExtractDirectory(string archivePath, string directoryPath)
    {
        using var archive = ZipFile.OpenRead(archivePath);

        var containingDirectory = Path.GetDirectoryName(archivePath);
        var directoryPrefix = directoryPath.Replace('\\', '/').TrimEnd('/') + "/";
        var entries = archive.Entries.Where(entry =>
        {
            var isFile = !entry.FullName.EndsWith('/');
            var isInDirectory = entry.FullName.StartsWith(directoryPrefix, StringComparison.OrdinalIgnoreCase);

            return isFile && isInDirectory;
        });

        if (containingDirectory is null)
        {
            ArchiveException.ThrowDirectoryNotFound(archivePath, directoryPath);
        }

        foreach (var entry in entries)
        {
            var destination = Paths.ResolveWithin(containingDirectory, entry.FullName);
            var destinationDir = Path.GetDirectoryName(destination);

            DirectoryException.ThrowIfNotExists(destinationDir);
            Directory.CreateDirectory(destinationDir);

            entry.ExtractToFile(destination, true);
        }
    }

    public static bool TopLevelDirectoryExists(string archivePath, string directoryName)
    {
        var entries = GetEntries(archivePath);
        var directoryPrefix = directoryName.NormalisePath().TrimEnd('/') + "/";

        return entries.Any(e => e.StartsWith(directoryPrefix, StringComparison.Ordinal));
    }

    private static readonly HashSet<string> CorruptArchivePaths = ["assets/dtg/academy/academyassetstest.ap"];

    private static bool IsCorruptArchive(string normalisedArchivePath)
    {
        return CorruptArchivePaths.Any(normalisedArchivePath.Contains);
    }

    // Archive entries are stored relative to the archive's own folder, so a product's Scenery/Trees/Pack.ap
    // holds Scenery/Trees/Oak.bin as Oak.bin. Returns null when the path is outside the archive's folder.
    public static string? GetEntryPath(string productDirectory, string archivePath, string productRelativePath)
    {
        var archiveDirectory = Path.GetDirectoryName(archivePath) ?? productDirectory;
        var archiveRelativeDirectory = Path.GetRelativePath(productDirectory, archiveDirectory).Replace('\\', '/');
        var unixPath = productRelativePath.Replace('\\', '/').TrimStart('/');

        if (archiveRelativeDirectory is ".")
        {
            return unixPath;
        }

        var prefix = archiveRelativeDirectory + "/";

        return unixPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? unixPath[prefix.Length..] : null;
    }

    // Returns the entry in the archive holding a product file. Entries relative to the archive's folder are the
    // norm, but a nested archive may still store the full product-relative path, so that is tried as well.
    public static string? FindProductEntry(string productDirectory, string archivePath, string productRelativePath)
    {
        var archiveRelativePath = GetEntryPath(productDirectory, archivePath, productRelativePath);

        if (archiveRelativePath is not null && EntryExists(archivePath, archiveRelativePath))
        {
            return archiveRelativePath;
        }

        var unixPath = productRelativePath.Replace('\\', '/').TrimStart('/');
        var isAlreadyChecked = string.Equals(unixPath, archiveRelativePath, StringComparison.OrdinalIgnoreCase);

        if (!isAlreadyChecked && EntryExists(archivePath, unixPath))
        {
            return unixPath;
        }

        return null;
    }

    public static bool EntryExists(string archivePath, string agnosticBlueprintIdPath)
    {
        lock (EntryExistsSyncObj)
        {
            var normalisedArchivePath = archivePath.NormalisePath();
            var normalisedBlueprintPath = agnosticBlueprintIdPath.NormalisePath();
            var cachedArchiveFiles = GetCachedEntries(archivePath, normalisedArchivePath);

            if (cachedArchiveFiles is not null)
            {
                Log.Debug("cache archive found {ArchivePath}", archivePath.ToRelativeGamePath());

                if (cachedArchiveFiles.Contains(normalisedBlueprintPath))
                {
                    return true;
                }

                Log.Debug("cache entry not found {ArchivePath} {Entry}", archivePath.ToRelativeGamePath(), agnosticBlueprintIdPath);

                return false;
            }

            if (IsCorruptArchive(normalisedArchivePath))
            {
                return false;
            }

            Log.Debug("checking entry exists {ArchivePath} {Entry}", archivePath.ToRelativeGamePath(), agnosticBlueprintIdPath);

            var entries = GetEntries(archivePath);
            return entries.Contains(normalisedBlueprintPath);
        }
    }

    public static List<string> ListFilesInPath(string archivePath, string directoryPath, string extension)
    {
        using var archive = ZipFile.OpenRead(archivePath);

        return archive.Entries
            .Where(entry =>
            {
                var isInDirectory = entry.FullName.StartsWith(directoryPath, StringComparison.OrdinalIgnoreCase);
                var hasExtension = entry.FullName.EndsWith(extension, StringComparison.OrdinalIgnoreCase);

                return isInDirectory && hasExtension;
            })
            .Select(entry => entry.FullName)
            .ToList();
    }

    private static HashSet<string> GetEntries(string archivePath)
    {
        lock (EntryExistsSyncObj)
        {
            if (IsCorruptArchive(archivePath.NormalisePath()))
            {
                return [];
            }

            var normalisedArchivePath = archivePath.NormalisePath();

            if (GetCachedEntries(archivePath, normalisedArchivePath) is {} cachedArchive)
            {
                return cachedArchive;
            }

            Log.Debug("indexing archive {Archive}", archivePath.ToRelativeGamePath());

            using var archive = ZipFile.OpenRead(archivePath);
            var entries = archive.Entries.Select(e => e.FullName.NormalisePath()).ToHashSet();

            Cache.ArchiveCache[normalisedArchivePath] = new ArchiveIndex(File.GetLastWriteTimeUtc(archivePath), entries);

            return entries;
        }
    }

    private static HashSet<string>? GetCachedEntries(string archivePath, string normalisedArchivePath)
    {
        if (!Cache.ArchiveCache.TryGetValue(normalisedArchivePath, out var index))
        {
            return null;
        }

        var isCurrent = index.LastWriteTimeUtc == File.GetLastWriteTimeUtc(archivePath);

        return isCurrent ? index.Entries : null;
    }
}
