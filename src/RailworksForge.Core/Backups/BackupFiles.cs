using System.Globalization;
using System.IO.Compression;

using RailworksForge.Core.Common;

using Serilog;

namespace RailworksForge.Core.Backups;

public static class BackupFiles
{
    private const string ReasonPrefix = "railworks-forge:";
    private const string ArchivePattern = "backup-*.zip";
    private const string TimestampFormat = "yyyy-MM-dd_HH-mm-ss";
    private const string StagingSuffix = ".forge-restore";

    public static void CreateFromDirectory(string backupDirectory, string sourceDirectory, BackupReason reason)
    {
        if (!Directory.Exists(sourceDirectory))
        {
            return;
        }

        var files = Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories);

        Create(backupDirectory, sourceDirectory, files, reason);
    }

    // A packed scenario is saved as loose files beside its archive, so the archived files the loose folder doesn't
    // replace yet are backed up too. Restoring them puts the archive's version back as loose files.
    public static void CreateFromDirectory(
        string backupDirectory,
        string sourceDirectory,
        ArchivedFolder archivedFolder,
        BackupReason reason)
    {
        var looseFiles = Directory.Exists(sourceDirectory)
            ? Directory.EnumerateFiles(sourceDirectory, "*", SearchOption.AllDirectories).ToList()
            : [];
        var looseEntryNames = looseFiles
            .Select(path => GetEntryName(sourceDirectory, path))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        using var source = ZipFile.OpenRead(archivedFolder.ArchivePath);

        var archivedEntries = new List<(ZipArchiveEntry Entry, string Name)>();

        foreach (var entry in source.Entries)
        {
            var path = entry.FullName.Replace('\\', '/');
            var isInFolder = path.StartsWith(archivedFolder.EntryPrefix, StringComparison.OrdinalIgnoreCase);
            var isFile = !string.IsNullOrEmpty(entry.Name);

            if (!isInFolder || !isFile)
            {
                continue;
            }

            var name = path[archivedFolder.EntryPrefix.Length..];

            if (!looseEntryNames.Contains(name))
            {
                archivedEntries.Add((entry, name));
            }
        }

        if (looseFiles.Count is 0 && archivedEntries.Count is 0)
        {
            return;
        }

        WriteBackup(backupDirectory, archive =>
        {
            WriteEntries(archive, sourceDirectory, looseFiles, reason);

            foreach (var (entry, name) in archivedEntries)
            {
                using var input = entry.Open();
                using var output = archive.CreateEntry(name).Open();

                input.CopyTo(output);
            }
        });
    }

    // Entries are stored relative to the root, so restoring extracts them back over the same folder.
    public static void Create(
        string backupDirectory,
        string rootDirectory,
        IEnumerable<string> files,
        BackupReason reason)
    {
        var existingFiles = files.Where(File.Exists).ToList();

        if (existingFiles.Count is 0)
        {
            return;
        }

        WriteBackup(backupDirectory, archive => WriteEntries(archive, rootDirectory, existingFiles, reason));
    }

    // A file that isn't loose is backed up from the archive the game would otherwise read it from, so a restore puts
    // that version back loose over whatever was written in its place.
    public static void Create(
        string backupDirectory,
        string rootDirectory,
        IEnumerable<string> files,
        string archivePath,
        BackupReason reason)
    {
        var looseFiles = new List<string>();
        var archivedNames = new List<string>();

        foreach (var path in files)
        {
            if (File.Exists(path))
            {
                looseFiles.Add(path);
            }
            else
            {
                archivedNames.Add(GetEntryName(rootDirectory, path));
            }
        }

        if (archivedNames.Count is 0 || !File.Exists(archivePath))
        {
            Create(backupDirectory, rootDirectory, looseFiles, reason);

            return;
        }

        // An archive the backup can't read must not stop the edit; the loose files are still worth keeping.
        ZipArchive source;

        try
        {
            source = ZipFile.OpenRead(archivePath);
        }
        catch (InvalidDataException exception)
        {
            Log.Warning(exception, "Could not read {Archive} to back up its files", archivePath);
            Create(backupDirectory, rootDirectory, looseFiles, reason);

            return;
        }

        using var sourceArchive = source;

        var archivedEntries = archivedNames
            .Select(name => (Entry: FindEntry(sourceArchive, name), Name: name))
            .Where(file => file.Entry is not null)
            .ToList();

        if (looseFiles.Count is 0 && archivedEntries.Count is 0)
        {
            return;
        }

        WriteBackup(backupDirectory, archive =>
        {
            WriteEntries(archive, rootDirectory, looseFiles, reason);

            foreach (var (entry, name) in archivedEntries)
            {
                using var input = entry!.Open();
                using var output = archive.CreateEntry(name).Open();

                input.CopyTo(output);
            }
        });
    }

    private static ZipArchiveEntry? FindEntry(ZipArchive archive, string name)
    {
        return archive.Entries.FirstOrDefault(entry =>
        {
            var entryName = entry.FullName.Replace('\\', '/').TrimStart('/');

            return entryName.Equals(name, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static void WriteBackup(string backupDirectory, Action<ZipArchive> write)
    {
        Directory.CreateDirectory(backupDirectory);

        var backupPath = Path.Join(backupDirectory, Utilities.GetBackupArchiveName());

        try
        {
            using var archive = ZipFile.Open(backupPath, ZipArchiveMode.Create);

            write(archive);
        }
        catch
        {
            // Disposing the archive finishes it, so a backup missing the file that failed would look complete.
            File.Delete(backupPath);
            throw;
        }
    }

    private static void WriteEntries(ZipArchive archive, string rootDirectory, List<string> files, BackupReason reason)
    {
        archive.Comment = ReasonPrefix + reason;

        foreach (var path in files)
        {
            archive.CreateEntryFromFile(path, GetEntryName(rootDirectory, path));
        }
    }

    private static string GetEntryName(string rootDirectory, string path)
    {
        return Path.GetRelativePath(rootDirectory, path).Replace('\\', '/');
    }

    public static List<BackupArchive> List(string backupDirectory)
    {
        if (!Directory.Exists(backupDirectory))
        {
            return [];
        }

        var backups = new List<BackupArchive>();

        foreach (var path in Directory.EnumerateFiles(backupDirectory, ArchivePattern))
        {
            if (Read(path) is {} backup)
            {
                backups.Add(backup);
            }
        }

        return backups.OrderByDescending(backup => backup.CreatedAt).ToList();
    }

    private static BackupArchive? Read(string path)
    {
        try
        {
            using var archive = ZipFile.OpenRead(path);

            var files = archive.Entries
                .Where(entry => !string.IsNullOrEmpty(entry.Name))
                .Select(entry => entry.FullName)
                .ToList();

            return new BackupArchive
            {
                Path = path,
                CreatedAt = ReadCreatedAt(path),
                Reason = ParseReason(archive.Comment),
                Files = files,
                Size = new FileInfo(path).Length,
            };
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            return null;
        }
    }

    private static DateTimeOffset ReadCreatedAt(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var hasTimestamp = name.Length >= "backup-".Length + TimestampFormat.Length;
        var timestamp = hasTimestamp ? name.Substring("backup-".Length, TimestampFormat.Length) : string.Empty;
        var styles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;

        if (DateTimeOffset.TryParseExact(
            timestamp,
            TimestampFormat,
            CultureInfo.InvariantCulture,
            styles,
            out var createdAt))
        {
            return createdAt;
        }

        return new DateTimeOffset(File.GetLastWriteTimeUtc(path));
    }

    private static BackupReason ParseReason(string? comment)
    {
        var hasReason = comment is not null && comment.StartsWith(ReasonPrefix, StringComparison.Ordinal);

        if (!hasReason)
        {
            return BackupReason.Unknown;
        }

        var name = comment![ReasonPrefix.Length..];

        return Enum.TryParse<BackupReason>(name, out var reason) ? reason : BackupReason.Unknown;
    }

    public static List<string> GetTargetPaths(BackupArchive backup, string targetDirectory)
    {
        return backup.Files
            .Select(file => Paths.GetWritePath(Paths.ResolveWithin(targetDirectory, file)))
            .ToList();
    }

    // Every file is extracted before any is moved into place, so an unreadable backup leaves the folder untouched.
    // A file that can't be moved into place, such as one the game has open, stops the restore with the files before
    // it already replaced; callers back up the folder first so that can be undone. Files added since are kept.
    public static Task<List<string>> Restore(
        BackupArchive backup,
        string targetDirectory,
        CancellationToken cancellationToken)
    {
        return Restore(backup, targetDirectory, static _ => true, cancellationToken);
    }

    public static async Task<List<string>> Restore(
        BackupArchive backup,
        string targetDirectory,
        Func<string, bool> includeFile,
        CancellationToken cancellationToken)
    {
        var staged = new List<(string Staging, string Destination)>();

        try
        {
            await using (var archive = await ZipFile.OpenReadAsync(backup.Path, cancellationToken))
            {
                foreach (var entry in archive.Entries.Where(entry => !string.IsNullOrEmpty(entry.Name)))
                {
                    if (!includeFile(entry.FullName))
                    {
                        continue;
                    }

                    var destination = Paths.GetWritePath(Paths.ResolveWithin(targetDirectory, entry.FullName));
                    var stagingPath = destination + StagingSuffix;

                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    await entry.ExtractToFileAsync(stagingPath, overwrite: true, cancellationToken);

                    staged.Add((stagingPath, destination));
                }
            }

            foreach (var (stagingPath, destination) in staged)
            {
                Paths.MoveIntoPlace(stagingPath, destination);
            }
        }
        finally
        {
            foreach (var (stagingPath, _) in staged)
            {
                File.Delete(stagingPath);
            }
        }

        var restored = staged.Select(file => file.Destination).ToList();

        await RefreshHashFiles(restored);

        return restored;
    }

    // The game checks a file against the .MD5 beside it, so a hash the backup didn't hold must match the restored file.
    private static async Task RefreshHashFiles(List<string> restored)
    {
        var restoredSet = restored.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var path in restored)
        {
            var hashPath = path + ".MD5";
            var isHashFile = path.EndsWith(".MD5", StringComparison.OrdinalIgnoreCase);
            var hasStaleHash = !isHashFile && !restoredSet.Contains(hashPath) && Paths.Exists(hashPath);

            if (hasStaleHash)
            {
                await Paths.CreateMd5HashFile(path);
            }
        }
    }

    // A file converted from the Tools menu may belong to a scenario or route, whose backups the app can restore.
    public static void CreateBeforeOverwrite(string path, BackupReason reason)
    {
        if (!File.Exists(path))
        {
            return;
        }

        var location = FindOwner(path);

        if (location.ScenarioDirectory is {} scenarioDirectory)
        {
            var scenarioId = Path.GetFileName(scenarioDirectory);

            CreateFromDirectory(BackupLocations.ForScenario(scenarioId), scenarioDirectory, reason);
        }
        else if (location.RouteDirectory is {} routeDirectory)
        {
            var routeId = Path.GetFileName(routeDirectory);

            Create(BackupLocations.ForRoute(routeId), routeDirectory, [path], reason);
        }
        else
        {
            var fileName = Path.GetFileName(path);

            Create(BackupLocations.ForFile(fileName), Path.GetDirectoryName(path)!, [path], reason);
        }
    }

    private sealed record BackupOwner(string? RouteDirectory, string? ScenarioDirectory);

    private static BackupOwner FindOwner(string path)
    {
        var routesDirectory = Paths.GetRoutesDirectory();
        var hasRoutesDirectory = !string.IsNullOrEmpty(Paths.GetGameDirectory());
        var relativePath = hasRoutesDirectory ? Path.GetRelativePath(routesDirectory, path) : path;
        var isInsideRoutes = hasRoutesDirectory && !Path.IsPathRooted(relativePath) && !relativePath.StartsWith("..");
        var segments = relativePath.Split(Path.DirectorySeparatorChar);
        var isInRouteFolder = isInsideRoutes && segments.Length >= 2;

        if (!isInRouteFolder)
        {
            return new BackupOwner(null, null);
        }

        var routeDirectory = Path.Join(routesDirectory, segments[0]);
        var isInScenarioFolder = segments.Length >= 4 && segments[1].Equals(
            "Scenarios",
            StringComparison.OrdinalIgnoreCase);
        var scenarioDirectory = isInScenarioFolder ? Path.Join(routeDirectory, segments[1], segments[2]) : null;

        return new BackupOwner(routeDirectory, scenarioDirectory);
    }
}
