using System.IO.Compression;
using System.Text;

using Serilog;

using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;

namespace RailworksForge.Core.Packaging;

public class Packager
{
    private IProgress<InstallProgress>? _progress;

    private InstallStage _stage;
    private string _packageName = string.Empty;

    private static readonly HashSet<string> ForbiddenExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".bak",
        ".pak",
        ".tgt",
        ".cost",
    };

    public static async Task<PackagePreview> Preview(string filename, CancellationToken cancellationToken)
    {
        Paths.ThrowIfNoGameDirectory();

        var gameDirectory = Paths.GetGameDirectory();
        var packageName = Path.GetFileNameWithoutExtension(filename);

        await using var package = await PackageArchive.Open(filename, cancellationToken);

        var writes = await PlanWrites(package, gameDirectory, cancellationToken);
        var replacedPaths = GetReplacedPaths(writes);
        var replacedFiles = replacedPaths.ConvertAll(path => Path.GetRelativePath(gameDirectory, path));
        var replacedSize = replacedPaths.Sum(path => new FileInfo(path).Length);

        return new PackagePreview
        {
            PackagePath = filename,
            Name = packageName,
            Author = package.Author,
            IsAlreadyInstalled = IsInstalled(packageName),
            FileCount = writes.Count,
            ReplacedFiles = replacedFiles,
            ReplacedSize = replacedSize,
        };
    }

    public async Task InstallPackage(string filename, bool backUpReplacedFiles, IProgress<InstallProgress> progress)
    {
        _progress = progress;

        Paths.ThrowIfNoGameDirectory();

        var packageName = Path.GetFileNameWithoutExtension(filename);

        _packageName = packageName;
        RaisePackageInstallProgress(InstallStage.Installing);

        if (IsInstalled(packageName))
        {
            RaisePackageInstallProgress(InstallStage.AlreadyInstalled);

            Log.Information("package {Package} already installed", packageName);
            return;
        }

        await ProcessPackage(filename, backUpReplacedFiles);
    }

    private static bool IsInstalled(string packageName)
    {
        var packageInfo = InstalledPackages.GetInfoPath(packageName);

        return Paths.Exists(packageInfo);
    }

    private void RaisePackageInstallProgress(int progress, int filesProcessed, int fileCount)
    {
        var args = new InstallProgress
        {
            Stage = _stage,
            PackageName = _packageName,
            Progress = progress,
            FilesProcessed = filesProcessed,
            FileCount = fileCount,
            IsLoading = true,
        };

        _progress?.Report(args);
    }

    private void RaisePackageInstallProgress(InstallStage stage, bool isLoading = true)
    {
        _stage = stage;

        var args = new InstallProgress
        {
            Stage = _stage,
            PackageName = _packageName,
            Progress = 0,
            IsLoading = isLoading,
        };

        _progress?.Report(args);
    }

    private async Task ProcessPackage(string filename, bool backUpReplacedFiles)
    {
        var gameDirectory = Paths.GetGameDirectory();

        await using var packageArchive = await PackageArchive.Open(filename, CancellationToken.None);

        var package = new Package
        {
            Name = _packageName,
            Author = packageArchive.Author,
            Protection = packageArchive.Protection,
            Assets = [],
        };

        RaisePackageInstallProgress(InstallStage.Scanning);

        var zeroByteEntryCount = packageArchive.Archive.Entries.Count(entry => entry.Length == 0L);

        if (zeroByteEntryCount > 0)
        {
            Log.Information("installation for package {Package} encountered files with 0 bytes", filename);
        }

        var writes = await PlanWrites(packageArchive, gameDirectory, CancellationToken.None);

        if (backUpReplacedFiles)
        {
            RaisePackageInstallProgress(InstallStage.BackingUp);

            var replacedPaths = GetReplacedPaths(writes);
            var backupDirectory = BackupLocations.ForPackage(_packageName);

            BackupFiles.Create(backupDirectory, gameDirectory, replacedPaths, BackupReason.PackageInstall);
        }

        RaisePackageInstallProgress(InstallStage.ClearingCache);

        DeleteAllBlueprintsPak();

        var reportedProgress = -1;

        for (var i = 0; i < writes.Count; i++)
        {
            var write = writes[i];
            var progress = (int) Math.Ceiling((double)(100 * i) / writes.Count);

            if (progress != reportedProgress)
            {
                reportedProgress = progress;
                RaisePackageInstallProgress(progress, i + 1, writes.Count);
            }

            await Write(write);

            var assetKey = Path.GetRelativePath(gameDirectory, write.TargetPath).Replace('/', '\\');

            package.Assets.Add(assetKey);
        }

        package.SavePackageInfo();

        RaisePackageInstallProgress(InstallStage.Installed, false);
    }

    private static List<string> GetReplacedPaths(List<PackageWrite> writes)
    {
        return writes
            .Select(write => write.TargetPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(File.Exists)
            .ToList();
    }

    private static async Task<List<PackageWrite>> PlanWrites(
        PackageArchive package,
        string gameDirectory,
        CancellationToken cancellationToken)
    {
        var writes = new List<PackageWrite>();

        foreach (var entry in package.Archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (entry.Length is 0)
            {
                continue;
            }

            var entryRelativePath = entry.FullName[package.EntryNameIndex..].Replace('\\', '/').TrimStart('/');
            var entryFilename = Path.GetFileName(entryRelativePath);
            var resolvedGamePath = Paths.ResolveWithin(gameDirectory, entryRelativePath);
            var entryGamePath = Paths.GetWritePath(resolvedGamePath);

            var entryWrites = entryFilename switch
            {
                "Scenarios.bin" => [],
                "Route.xml" => await PlanRouteDotXml(entry, entryGamePath),
                "ScenarioInfo.xml" => await PlanScenarioInfoDotXml(entry, entryGamePath),
                _ => PlanRpkEntry(entry, entryGamePath),
            };

            writes.AddRange(entryWrites);
        }

        return writes;
    }

    private static async Task Write(PackageWrite write)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(write.TargetPath)!);
        Paths.ClearReadOnly(write.TargetPath);

        if (write.Entry is {} entry)
        {
            entry.ExtractToFile(write.TargetPath, true);

            return;
        }

        await File.WriteAllTextAsync(write.TargetPath, write.Content);
    }

    private static async Task<byte[]> ReadEntryBytes(ZipArchiveEntry entry)
    {
        var bytes = new byte[entry.Length];

        await using var stream = entry.Open();
        await stream.ReadExactlyAsync(bytes);

        return bytes;
    }

    private static string GetPackedXmlText(byte[] bytes)
    {
        var index = 37 * bytes[0] + 2;

        return Encoding.UTF8.GetString(bytes, index, bytes.Length - index);
    }

    private static async Task<List<PackageWrite>> PlanRouteDotXml(ZipArchiveEntry entry, string entryGamePath)
    {
        var bytes = await ReadEntryBytes(entry);
        var routeXmlText = GetPackedXmlText(bytes);
        var routesDirectory = Path.GetDirectoryName(entryGamePath)
            ?? throw new Exception($"failed to get directory path for {entry.FullName}");

        return SplitPropertiesXml(
            routeXmlText,
            "cRouteProperties",
            guid => Path.Join(guid, "RouteProperties.xml"),
            routesDirectory);
    }

    private static async Task<List<PackageWrite>> PlanScenarioInfoDotXml(ZipArchiveEntry entry, string entryGamePath)
    {
        var bytes = await ReadEntryBytes(entry);
        var scenarioXmlText = GetPackedXmlText(bytes);
        var routeDirectory = Path.GetDirectoryName(entryGamePath)
            ?? throw new Exception($"failed to get directory path for {entry.FullName}");

        return SplitPropertiesXml(
            scenarioXmlText,
            "cScenarioProperties",
            guid => Path.Join("Scenarios", guid, "ScenarioProperties.xml"),
            routeDirectory);
    }

    private static List<PackageWrite> SplitPropertiesXml(
        string xmlText,
        string elementName,
        Func<string, string> getRelativeOutputPath,
        string outputDirectory)
    {
        var results = new List<PackageWrite>();
        var separator = $"\t\t</{elementName}>";

        foreach (var str in xmlText.Split(separator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (str.Trim().Length == 0)
            {
                continue;
            }

            var xmlStr = str.Replace(
                $"<{elementName} d:id=",
                $"<{elementName} xmlns:d=\"http://www.kuju.com/TnT/2003/Delta\" d:version=\"1.0\" d:id="
            );

            var guid = ExtractGuid(xmlStr);

            // Each entry is written to a folder named by its ID; without a usable one it would share a folder with others.
            if (guid is null)
            {
                Log.Warning("Skipping a {Element} entry with no valid ID", elementName);
                continue;
            }

            var relativeOutputPath = getRelativeOutputPath(guid);
            var resolvedFileName = Paths.ResolveWithin(outputDirectory, relativeOutputPath);
            var fileName = Paths.GetWritePath(resolvedFileName);
            var content = $"<?xml version=\"1.0\" encoding=\"utf-8\"?>{Environment.NewLine}{xmlStr}{separator}{Environment.NewLine}";

            results.Add(new PackageWrite { TargetPath = fileName, Content = content });
        }

        return results;
    }

    private static List<PackageWrite> PlanRpkEntry(ZipArchiveEntry entry, string entryGamePath)
    {
        var isForbidden = ForbiddenExtensions.Contains(Path.GetExtension(entryGamePath));

        if (isForbidden)
        {
            return [];
        }

        return [new PackageWrite { TargetPath = entryGamePath, Entry = entry }];
    }

    private static string? ExtractGuid(string value)
    {
        const string startTag = "<DevString d:type=\"cDeltaString\">";
        const string endTag = "</DevString>";

        var start = value.IndexOf(startTag, StringComparison.Ordinal);
        var valueStart = start + startTag.Length;
        var end = start < 0 ? -1 : value.IndexOf(endTag, valueStart, StringComparison.Ordinal);

        if (end < 0)
        {
            return null;
        }

        var candidate = value[valueStart..end].Trim();
        var isFolderName = candidate.Length > 0
            && candidate is not ("." or "..")
            && candidate.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
            && candidate.IndexOfAny(['/', '\\']) < 0;

        return isFolderName ? candidate : null;
    }

    internal static void DeleteAllBlueprintsPak()
    {
        var assets = Paths.GetAssetsDirectory();

        foreach (var provider in Directory.GetDirectories(assets, "*", Paths.AccessibleEntries))
        {
            foreach (var product in Directory.GetDirectories(provider, "*", Paths.AccessibleEntries))
            {
                var blueprintPaks = Directory
                    .EnumerateFiles(product, "*.pak", Paths.AccessibleEntries)
                    .Where(path => string.Equals(Path.GetFileName(path), "Blueprints.pak", StringComparison.OrdinalIgnoreCase));

                foreach (var target in blueprintPaks)
                {
                    try
                    {
                        Paths.DeleteFile(target);
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "Failed to remove file at {Path}", target);
                    }
                }
            }
        }
    }
}
