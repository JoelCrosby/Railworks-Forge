using System.IO.Compression;
using System.Text;

using Serilog;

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

    public async Task InstallPackage(string filename, IProgress<InstallProgress> progress)
    {
        _progress = progress;

        Paths.ThrowIfNoGameDirectory();

        var packageName = Path.GetFileNameWithoutExtension(filename);

        _packageName = packageName;
        RaisePackageInstallProgress(InstallStage.Installing);

        var packageInfo = Path.Join(Paths.GetGameDirectory(), "PackageInfo", $"{packageName}.pi");
        var installed = Paths.Exists(packageInfo);

        if (installed)
        {
            RaisePackageInstallProgress(InstallStage.AlreadyInstalled);

            Log.Information("package {Package} already installed", packageName);
            return;
        }

        await ProcessPackage(filename);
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

    private async Task ProcessPackage(string filename)
    {
        const string defaultAuthor = "RailSimulator";
        const Protection defaultProtection = Protection.Unprotected;

        var fileInfo = new FileInfo(filename);

        await using var filestream = fileInfo.OpenRead();

        var author = defaultAuthor;
        var eProtection = defaultProtection;
        var extension = Path.GetExtension(filename);
        var isRwp = extension.Equals(".rwp", StringComparison.OrdinalIgnoreCase);

        var entryNameIndex = 0;

        if (isRwp)
        {
            var header = await ReadRwpHeader(filestream, fileInfo.Name);

            author = header.Author;
            eProtection = header.Protection;
        }
        else
        {
            entryNameIndex = 1;
        }

        var package = new Package
        {
            Name = Path.GetFileNameWithoutExtension(fileInfo.Name),
            Author = author,
            Protection = eProtection,
            Assets = [],
        };

        await using var archiveStream = new OffsetReadStream(filestream, filestream.Position);
        using var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read);

        RaisePackageInstallProgress(InstallStage.Scanning);

        var zeroByteEntryCount = archive.Entries.Count(entry => entry.Length == 0L);

        if (zeroByteEntryCount > 0)
        {
            Log.Information("installation for package {Package} encountered files with 0 bytes", filename);
        }

        RaisePackageInstallProgress(InstallStage.ClearingCache);

        DeleteAllBlueprintsPak();

        var gameDirectory = Paths.GetGameDirectory();
        var entryCount = archive.Entries.Count;
        var reportedProgress = -1;

        for (var i = 0; i < entryCount; i++)
        {
            var entry = archive.Entries[i];
            var progress = (int) Math.Ceiling((double)(100 * i) / entryCount);

            if (progress != reportedProgress)
            {
                reportedProgress = progress;
                RaisePackageInstallProgress(progress, i + 1, entryCount);
            }

            if (entry.Length is 0)
            {
                continue;
            }

            var entryRelativePath = entry.FullName[entryNameIndex..].Replace('\\', '/').TrimStart('/');
            var entryFilename = Path.GetFileName(entryRelativePath);
            var resolvedGamePath = Paths.ResolveWithin(gameDirectory, entryRelativePath);
            var entryGamePath = Paths.GetWritePath(resolvedGamePath);

            var writtenPaths = entryFilename switch
            {
                "Scenarios.bin" => [],
                "Route.xml" => await ExtractRouteDotXml(entry, entryGamePath),
                "ScenarioInfo.xml" => await ExtractScenarioInfoDotXml(entry, entryGamePath),
                _ => ExtractRpkEntry(entry, entryGamePath),
            };

            foreach (var writtenPath in writtenPaths)
            {
                var assetKey = Path.GetRelativePath(gameDirectory, writtenPath).Replace('/', '\\');

                package.Assets.Add(assetKey);
            }
        }

        package.SavePackageInfo();

        RaisePackageInstallProgress(InstallStage.Installed, false);
    }

    private sealed record RwpHeader(string Author, Protection Protection);

    // An .rwp starts with the author's name and a protection flag before the zip data.
    private static async Task<RwpHeader> ReadRwpHeader(Stream stream, string packageName)
    {
        var authorLength = stream.ReadByte();

        try
        {
            var isTruncated = authorLength < 0;

            if (isTruncated)
            {
                throw new EndOfStreamException();
            }

            var authorBytes = new byte[authorLength];

            await stream.ReadExactlyAsync(authorBytes);

            var protection = stream.ReadByte();

            if (protection < 0)
            {
                throw new EndOfStreamException();
            }

            return new RwpHeader(Encoding.UTF8.GetString(authorBytes), (Protection)protection);
        }
        catch (EndOfStreamException exception)
        {
            throw new InvalidDataException($"{packageName} is empty or truncated, so it is not a valid package.", exception);
        }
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

    private static async Task<List<string>> ExtractRouteDotXml(ZipArchiveEntry entry, string entryGamePath)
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

    private static async Task<List<string>> ExtractScenarioInfoDotXml(ZipArchiveEntry entry, string entryGamePath)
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

    private static List<string> SplitPropertiesXml(
        string xmlText,
        string elementName,
        Func<string, string> getRelativeOutputPath,
        string outputDirectory)
    {
        var results = new List<string>();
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
            var fileInfo = new FileInfo(fileName);

            Directory.CreateDirectory(fileInfo.DirectoryName!);

            if (fileInfo.Exists)
            {
                fileInfo.Attributes = FileAttributes.Normal;
            }

            using (var text = fileInfo.CreateText())
            {
                text.WriteLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
                text.Write(xmlStr);
                text.WriteLine(separator);
            }

            results.Add(fileName);
        }

        return results;
    }

    private static List<string> ExtractRpkEntry(ZipArchiveEntry entry, string entryGamePath)
    {
        var isForbidden = ForbiddenExtensions.Contains(Path.GetExtension(entryGamePath));

        if (isForbidden)
        {
            return [];
        }

        Directory.CreateDirectory(Path.GetDirectoryName(entryGamePath)!);
        Paths.ClearReadOnly(entryGamePath);
        entry.ExtractToFile(entryGamePath, true);

        return [entryGamePath];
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

    private static void DeleteAllBlueprintsPak()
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
