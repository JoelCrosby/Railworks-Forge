using System.Globalization;

using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;

using Serilog;

namespace RailworksForge.Core.Packaging;

// The game's own package utility and Railworks Forge both record an installed package in PackageInfo/<name>.pi:
// the file count, author and protection, then one line per installed file, then a hash.
public static class InstalledPackages
{
    private const int HeaderLineCount = 3;

    private static readonly EnumerationOptions RecordFiles = new()
    {
        IgnoreInaccessible = true,
        MatchCasing = MatchCasing.CaseInsensitive,
    };

    internal static string GetInfoDirectory()
    {
        return Path.Join(Paths.GetGameDirectory(), "PackageInfo");
    }

    internal static string GetInfoPath(string packageName)
    {
        return Path.Join(GetInfoDirectory(), $"{packageName}.pi");
    }

    public static List<InstalledPackage> List()
    {
        Paths.ThrowIfNoGameDirectory();

        var directory = GetInfoDirectory();

        if (!Directory.Exists(directory))
        {
            return [];
        }

        return Directory
            .EnumerateFiles(directory, "*.pi", RecordFiles)
            .Select(Read)
            .OfType<InstalledPackage>()
            .OrderBy(package => package.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static InstalledPackage? Read(string recordPath)
    {
        try
        {
            var lines = File.ReadAllLines(recordPath);

            if (lines.Length <= HeaderLineCount)
            {
                return null;
            }

            var name = Path.GetFileNameWithoutExtension(recordPath);
            var listedFiles = lines[HeaderLineCount..^1].Where(line => line.Length > 0).ToList();
            var hasCount = int.TryParse(lines[0], NumberStyles.None, CultureInfo.InvariantCulture, out var count);
            var files = hasCount ? listedFiles.Take(count).ToList() : listedFiles;

            return new InstalledPackage
            {
                Name = name,
                Author = lines[1],
                Files = files,
                HasInstallBackup = FindInstallBackups(name, File.GetLastWriteTimeUtc(recordPath)).Count > 0,
            };
        }
        catch (IOException exception)
        {
            Log.Warning(exception, "Could not read the package record {Path}", recordPath);

            return null;
        }
    }

    // The backup is made at the start of an install and the record written at its end, so a backup made after the
    // record belongs to a later install that was never recorded. Newest first.
    private static List<BackupArchive> FindInstallBackups(string packageName, DateTime recordedAt)
    {
        var recordedAtTime = new DateTimeOffset(recordedAt, TimeSpan.Zero);

        return BackupFiles
            .List(BackupLocations.ForPackage(packageName))
            .FindAll(backup => backup.Reason is BackupReason.PackageInstall && backup.CreatedAt <= recordedAtTime);
    }

    // Files another installed package also lists are left in place, and so are the replaced files that the install
    // backup would put back over them.
    public static async Task<UninstallResult> Uninstall(InstalledPackage package, CancellationToken cancellationToken)
    {
        Paths.ThrowIfNoGameDirectory();

        var gameDirectory = Paths.GetGameDirectory();
        var recordPath = Paths.GetActualPathFromInsensitive(GetInfoPath(package.Name))
            ?? throw new FileNotFoundException($"the package {package.Name} is not installed");
        var recordedAt = File.GetLastWriteTimeUtc(recordPath);
        var sharedFiles = GetFilesOfOtherPackages(package);
        var emptiedDirectories = new HashSet<string>(StringComparer.Ordinal);
        var deletedFiles = 0;
        var keptFiles = 0;

        foreach (var file in package.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (sharedFiles.Contains(NormaliseRecordPath(file)))
            {
                keptFiles++;
                continue;
            }

            if (FindInstalledFile(gameDirectory, file) is not {} path)
            {
                continue;
            }

            Paths.DeleteFile(path);
            emptiedDirectories.Add(Path.GetDirectoryName(path)!);
            deletedFiles++;
        }

        RemoveEmptyDirectories(emptiedDirectories, gameDirectory);

        var restoredFiles = await RestoreInstallBackup(
            package.Name,
            recordedAt,
            gameDirectory,
            sharedFiles,
            cancellationToken);

        Paths.DeleteFile(recordPath);
        Packager.DeleteAllBlueprintsPak();

        return new UninstallResult
        {
            DeletedFiles = deletedFiles,
            SharedFiles = keptFiles,
            RestoredFiles = restoredFiles,
        };
    }

    private static HashSet<string> GetFilesOfOtherPackages(InstalledPackage package)
    {
        var otherPackages = List().Where(other => !other.Name.Equals(package.Name, StringComparison.OrdinalIgnoreCase));
        var files = otherPackages.SelectMany(other => other.Files).Select(NormaliseRecordPath);

        return files.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static string NormaliseRecordPath(string path)
    {
        return path.Replace('\\', '/').TrimStart('/');
    }

    private static string? FindInstalledFile(string gameDirectory, string recordedFile)
    {
        try
        {
            var path = Paths.ResolveWithin(gameDirectory, NormaliseRecordPath(recordedFile));

            return Paths.GetActualPathFromInsensitive(path);
        }
        catch (InvalidDataException exception)
        {
            Log.Warning(exception, "Skipping the recorded file {File}, which is outside the game folder", recordedFile);

            return null;
        }
    }

    // Folders directly inside the game folder or one level below, such as Assets/Kuju or Content/Routes, are kept
    // even when empty, since the game expects them.
    private static void RemoveEmptyDirectories(HashSet<string> directories, string gameDirectory)
    {
        const int minimumRemovableDepth = 3;

        foreach (var start in directories.OrderByDescending(directory => directory.Length))
        {
            var directory = start;

            while (true)
            {
                var relativePath = Path.GetRelativePath(gameDirectory, directory);
                var depth = relativePath.Split(Path.DirectorySeparatorChar).Length;
                var isOutside = relativePath.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(
                    relativePath);
                var canRemove = !isOutside && depth >= minimumRemovableDepth && Directory.Exists(directory);

                if (!canRemove || Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    break;
                }

                Directory.Delete(directory);
                directory = Path.GetDirectoryName(directory)!;
            }
        }
    }

    private static async Task<int> RestoreInstallBackup(
        string packageName,
        DateTime recordedAt,
        string gameDirectory,
        HashSet<string> sharedFiles,
        CancellationToken cancellationToken)
    {
        var backups = FindInstallBackups(packageName, recordedAt);

        if (backups.Count == 0)
        {
            return 0;
        }

        // A reinstall, or a retry after a failed install, backs up the package's own files from the attempt before,
        // so only the oldest backup holds the files that were there before the package.
        var originals = backups[^1];
        var restored = await BackupFiles.Restore(
            originals,
            gameDirectory,
            file => !sharedFiles.Contains(file),
            cancellationToken);

        // Their files are back in place, and a later uninstall must not put them back again.
        foreach (var backup in backups)
        {
            File.Delete(backup.Path);
        }

        return restored.Count;
    }
}
