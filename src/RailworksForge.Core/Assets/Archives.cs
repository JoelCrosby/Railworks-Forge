using System.IO.Compression;
using System.Text;

using RailworksForge.Core.Common;
using RailworksForge.Core.Exceptions;
using RailworksForge.Core.Extensions;

using Serilog;
using Serilog.Events;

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

    // Every archive in a route folder adds to the route, and where two hold the same file the game reads it from the
    // first: MainContent.ap, then the rest by name.
    public static List<string> GetRouteArchives(string routeDirectory)
    {
        if (!Directory.Exists(routeDirectory))
        {
            return [];
        }

        var archives = Paths.EnumerateArchives(routeDirectory).ToList();

        archives.Sort(CompareRouteArchives);

        return archives;
    }

    // An entry's whole content, read straight into an array of its size.
    public static byte[] ReadAllBytes(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        var content = new byte[entry.Length];

        stream.ReadExactly(content);

        return content;
    }

    private static int CompareRouteArchives(string first, string second)
    {
        var firstName = Path.GetFileName(first);
        var secondName = Path.GetFileName(second);
        var firstIsMain = firstName.Equals("MainContent.ap", StringComparison.OrdinalIgnoreCase);
        var secondIsMain = secondName.Equals("MainContent.ap", StringComparison.OrdinalIgnoreCase);

        if (firstIsMain != secondIsMain)
        {
            return firstIsMain ? -1 : 1;
        }

        return StringComparer.OrdinalIgnoreCase.Compare(firstName, secondName);
    }

    public static string GetTextFileContentFromPath(string archivePath, string filePath)
    {
        var content = ReadEntry(archivePath, ToEntryName(filePath));

        if (content is null)
        {
            ArchiveException.ThrowFileNotFound(archivePath, filePath);
        }

        return DecodeText(content);
    }

    public static byte[] GetFileBytesFromPath(string archivePath, string filePath)
    {
        var content = ReadEntry(archivePath, ToEntryName(filePath));

        if (content is null)
        {
            ArchiveException.ThrowFileNotFound(archivePath, filePath);
        }

        return content;
    }

    public static string? TryGetTextFileContentFromPath(string archivePath, string filePath)
    {
        var content = ReadEntry(archivePath, ToEntryName(filePath));

        return content is null ? null : DecodeText(content);
    }

    public static byte[]? ReadFileBytes(string archivePath, string filePath)
    {
        try
        {
            var normalisedArchivePath = archivePath.NormalisePath();
            var archiveEntryFilepath = ToEntryName(filePath);
            var normalisedEntryFilepath = archiveEntryFilepath.NormalisePath();
            var isKnownMissing = GetCachedEntries(archivePath, normalisedArchivePath) is {} cachedArchive
                && !cachedArchive.Contains(normalisedEntryFilepath);

            if (isKnownMissing)
            {
                return null;
            }

            var content = ReadEntry(archivePath, archiveEntryFilepath);

            if (content is not null && Log.IsEnabled(LogEventLevel.Debug))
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

    // Entry names always use '/', while callers may build the path with the platform's separator.
    private static string ToEntryName(string filePath)
    {
        return filePath.Replace('\\', '/').TrimStart('/');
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

        return ReadAllBytes(entry);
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

        var entryPath = ToEntryName(filePath);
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

            if (!IsExtracted(entry, destinationFile))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destinationFile)!);
                entry.ExtractToFile(destinationFile, true);
            }

            output.Add(destinationFile);
        }

        return output;
    }

    // Files already on disk are kept when overwrite is false, so loose copies the user has edited aren't replaced.
    public static void ExtractDirectory(string archivePath, string directoryPath, bool overwrite = true)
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
            var resolvedDestination = Paths.ResolveWithin(containingDirectory, entry.FullName);
            var destination = Paths.GetWritePath(resolvedDestination);
            var destinationDir = Path.GetDirectoryName(destination);

            DirectoryException.ThrowIfNotExists(destinationDir);

            if (!overwrite && File.Exists(destination))
            {
                continue;
            }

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
        foreach (var corruptPath in CorruptArchivePaths)
        {
            if (normalisedArchivePath.Contains(corruptPath, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    // Archive entries are stored relative to the archive's own folder, so a product's Scenery/Trees/Pack.ap
    // holds Scenery/Trees/Oak.bin as Oak.bin. Returns null when the path is outside the archive's folder.
    public static string? GetEntryPath(string productDirectory, string archivePath, string productRelativePath)
    {
        var archiveDirectory = Path.GetDirectoryName(archivePath) ?? productDirectory;
        var archiveRelativeDirectory = Path.GetRelativePath(productDirectory, archiveDirectory).Replace('\\', '/');
        var unixPath = ToEntryName(productRelativePath);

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

        var unixPath = ToEntryName(productRelativePath);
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
            var entries = GetEntries(archivePath, normalisedArchivePath);
            var exists = entries.Contains(normalisedBlueprintPath);

            if (!exists && Log.IsEnabled(LogEventLevel.Debug))
            {
                Log.Debug("entry not found {ArchivePath} {Entry}", archivePath.ToRelativeGamePath(), agnosticBlueprintIdPath);
            }

            return exists;
        }
    }

    private static HashSet<string> GetEntries(string archivePath)
    {
        return GetEntries(archivePath, archivePath.NormalisePath());
    }

    private static HashSet<string> GetEntries(string archivePath, string normalisedArchivePath)
    {
        lock (EntryExistsSyncObj)
        {
            if (GetCachedEntries(archivePath, normalisedArchivePath) is {} cachedArchive)
            {
                return cachedArchive;
            }

            if (IsCorruptArchive(normalisedArchivePath))
            {
                return [];
            }

            if (Log.IsEnabled(LogEventLevel.Debug))
            {
                Log.Debug("indexing archive {Archive}", archivePath.ToRelativeGamePath());
            }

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
