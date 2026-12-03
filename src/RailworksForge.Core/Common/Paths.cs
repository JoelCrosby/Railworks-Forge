using System.Security.Cryptography;

using AngleSharp.Text;

using RailworksForge.Core.Config;
using RailworksForge.Core.Exceptions;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Routes;

namespace RailworksForge.Core.Common;

public static class Paths
{
    public enum Platform
    {
        Linux = 0,
        Osx = 1,
        Windows = 2,
    }

    private const string PrimaryDirName = nameof(RailworksForge);

    private const string InstallPathRegKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Railsimulator.com\RailWorks";
    private const string InstallPathRegKeyValueName = "Install_Path";

    public static Platform GetPlatform()
    {
        if (OperatingSystem.IsWindows())
        {
            return Platform.Windows;
        }

        if (OperatingSystem.IsMacOS())
        {
            return Platform.Osx;
        }

        return Platform.Linux;
    }

    // Environment variables such as HOME or HOMEPATH may be unset, which would leave a path relative to the working
    // directory; the profile folder is always resolved.
    public static string GetHomeDirectory()
    {
        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    // Worked out once, so settings, logs and caches can't end up split across two folders within one session.
    private static readonly Lazy<string> ConfigurationFolder = new(() => GetUserFolder("XDG_CONFIG_HOME", ".config"));
    private static readonly Lazy<string> CacheFolder = new(() => GetUserFolder("XDG_CACHE_HOME", ".cache"));

    public static string GetConfigurationFolder()
    {
        return ConfigurationFolder.Value;
    }

    public static string GetCacheFolder()
    {
        return CacheFolder.Value;
    }

    // A folder the app already created is kept, so existing settings aren't left behind: on Linux one in the default
    // place wins over the XDG base directory, and on Windows one under HOMEDRIVE and HOMEPATH, which older versions
    // used and which can differ from the profile folder.
    private static string GetUserFolder(string xdgVariable, string defaultFolderName)
    {
        var defaultFolder = Path.Join(GetHomeDirectory(), defaultFolderName, PrimaryDirName);

        if (Directory.Exists(defaultFolder))
        {
            return defaultFolder;
        }

        if (OperatingSystem.IsWindows())
        {
            var legacyFolder = GetLegacyWindowsFolder(defaultFolderName);

            return legacyFolder is not null && Directory.Exists(legacyFolder) ? legacyFolder : defaultFolder;
        }

        var xdgBase = OperatingSystem.IsLinux() ? Environment.GetEnvironmentVariable(xdgVariable) : null;
        var hasXdgBase = Path.IsPathFullyQualified(xdgBase ?? string.Empty);

        return hasXdgBase ? Path.Join(xdgBase, PrimaryDirName) : defaultFolder;
    }

    private static string? GetLegacyWindowsFolder(string folderName)
    {
        var homeDrive = Environment.GetEnvironmentVariable("HOMEDRIVE");
        var homePath = Environment.GetEnvironmentVariable("HOMEPATH");
        var hasLegacyHome = !string.IsNullOrEmpty(homeDrive) && !string.IsNullOrEmpty(homePath);

        return hasLegacyHome ? Path.Join(homeDrive + homePath, folderName, PrimaryDirName) : null;
    }

    private static string _gameDirectory = string.Empty;

    public static string GetGameDirectory()
    {
        return _gameDirectory;
    }

    public static void SetGameDirectory(string configuredPath)
    {
        var hasConfiguredPath = IsValidGameDirectory(configuredPath);
        var detectedPath = hasConfiguredPath ? null : DetectGameDirectory();

        OverrideGameDirectory(detectedPath ?? configuredPath);
    }

    internal static void OverrideGameDirectory(string path)
    {
        _gameDirectory = path;
        _assetsDirectory = null;
        _routesDirectory = null;
    }

    public static void ThrowIfNoGameDirectory()
    {
        if (!IsValidGameDirectory(_gameDirectory))
        {
            throw new GameDirectoryException(_gameDirectory);
        }
    }

    private static string? DetectGameDirectory()
    {
        var registeredPath = OperatingSystem.IsWindows()
            ? SteamLibraries.ReadRegistryPath(InstallPathRegKey, InstallPathRegKeyValueName)
            : null;

        var detectedPath = SteamLibraries
            .GetGameDirectoryCandidates()
            .Prepend(registeredPath)
            .FirstOrDefault(IsValidGameDirectory);

        if (detectedPath is null)
        {
            return null;
        }

        // Steam records its own folder as "c:/program files (x86)/steam", which wouldn't match the same path elsewhere.
        var fullPath = Path.GetFullPath(detectedPath);

        return GetActualPathFromInsensitive(fullPath) ?? fullPath;
    }

    // People also pick the Assets or Content folder, or the Steam library that holds the game.
    public static string? LocateGameDirectory(string path)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(path);

        string?[] candidates =
        [
            path,
            Path.GetDirectoryName(trimmed),
            Path.Join(trimmed, "RailWorks"),
            Path.Join(trimmed, "common", "RailWorks"),
            Path.Join(trimmed, "steamapps", "common", "RailWorks"),
        ];

        return candidates.FirstOrDefault(IsValidGameDirectory);
    }

    public static bool IsValidGameDirectory(string? path)
    {

        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return false;
        }

        var hasAssets = Exists(Path.Join(path, "Assets"), path);
        var hasContent = Exists(Path.Join(path, "Content"), path);

        return hasAssets && hasContent;
    }

    private static string? _assetsDirectory;

    public static string GetAssetsDirectory()
    {
        if (string.IsNullOrEmpty(_assetsDirectory))
        {
            _assetsDirectory = Path.Join(GetGameDirectory(), "Assets");
        }

        return _assetsDirectory;
    }

    internal static void OverrideAssetsDirectory(string? path)
    {
        _assetsDirectory = path;
    }

    // Guards against archive entries such as "..\..\.bashrc" writing outside the directory being extracted into.
    public static string ResolveWithin(string rootDirectory, string relativePath)
    {
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(rootDirectory));
        var normalisedRelativePath = relativePath.Replace('\\', '/').TrimStart('/');
        var fullPath = Path.GetFullPath(Path.Join(root, normalisedRelativePath));
        var isInsideRoot = fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal);

        if (!isInsideRoot)
        {
            throw new InvalidDataException($"path '{relativePath}' resolves outside '{rootDirectory}'");
        }

        return fullPath;
    }

    public static string GetContentDirectory()
    {
        return Path.Join(GetGameDirectory(), "Content");
    }

    private static string? _routesDirectory;

    public static string GetRoutesDirectory()
    {
        if (string.IsNullOrEmpty(_routesDirectory))
        {
            _routesDirectory = Path.Join(GetContentDirectory(), "Routes");
        }

        return _routesDirectory;
    }

    public static string ToWindowsPath(this string path)
    {
        if (GetPlatform() is Platform.Windows) return path;

        return path.Replace("/", @"\").ReplaceFirst(@"\", @"z:\");
    }

    public static bool Exists(string path, string? rootPath = null)
    {
        // The file system already ignores case here, and listing each directory to find the real casing is slow.
        if (IsFileSystemCaseInsensitive)
        {
            return Path.Exists(NormaliseSeparators(path));
        }

        rootPath ??= GetGameDirectory();
        return GetActualPathFromInsensitive(path, rootPath) is not null;
    }

    // Windows and macOS match file names case-insensitively, so an existing path can still have the wrong case.
    private static readonly bool IsFileSystemCaseInsensitive = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    private static string NormaliseSeparators(string path)
    {
        return path
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);
    }

    private static readonly EnumerationOptions CaseInsensitiveEntryOptions = new()
    {
        MatchCasing = MatchCasing.CaseInsensitive,
        MatchType = MatchType.Simple,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
    };

    // Resolves a path whose components may have the wrong case, returning the casing used on disk.
    public static string? GetActualPathFromInsensitive(string path, string? rootPath = null)
    {
        var normalisedPath = NormaliseSeparators(path);
        var exists = Path.Exists(normalisedPath);

        if (!IsFileSystemCaseInsensitive && exists)
        {
            return normalisedPath;
        }

        // A case-insensitive file system has already looked for every casing, so a miss needs no directory listings.
        if (IsFileSystemCaseInsensitive && !exists)
        {
            return null;
        }

        var root = string.IsNullOrEmpty(rootPath) ? null : Path.TrimEndingDirectorySeparator(rootPath);
        var isUnderRoot = root is not null
            && normalisedPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        var basePath = isUnderRoot ? root! : Path.GetPathRoot(normalisedPath) ?? string.Empty;
        var relative = normalisedPath[basePath.Length..];
        var parts = relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

        foreach (var part in parts)
        {
            var exactPath = Path.Join(basePath, part);

            // On a case-sensitive file system an exact hit already has the right case, so the directory listing is skipped.
            if (!IsFileSystemCaseInsensitive && Path.Exists(exactPath))
            {
                basePath = exactPath;
                continue;
            }

            if (!Directory.Exists(basePath))
            {
                return null;
            }

            if (FindEntryIgnoringCase(basePath, part) is {} match)
            {
                basePath = match;
                continue;
            }

            // Windows also resolves 8.3 short names such as RUNNER~1, which no listed entry is called.
            if (IsFileSystemCaseInsensitive && Path.Exists(exactPath))
            {
                basePath = exactPath;
                continue;
            }

            return null;
        }

        return basePath;
    }

    // For a file about to be written: the folders and file that already exist keep their casing on disk, so the write
    // replaces them rather than creating a sibling that only differs in case, which the game could load instead.
    public static string GetWritePath(string path)
    {
        var normalisedPath = NormaliseSeparators(path);

        if (IsFileSystemCaseInsensitive || Path.Exists(normalisedPath))
        {
            return normalisedPath;
        }

        var basePath = Path.GetPathRoot(normalisedPath) ?? string.Empty;
        var parts = normalisedPath[basePath.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);

        for (var index = 0; index < parts.Length; index++)
        {
            var exactPath = Path.Join(basePath, parts[index]);

            if (Path.Exists(exactPath))
            {
                basePath = exactPath;
                continue;
            }

            var match = Directory.Exists(basePath) ? FindEntryIgnoringCase(basePath, parts[index]) : null;

            if (match is null)
            {
                var missingPart = string.Join(Path.DirectorySeparatorChar, parts[index..]);

                return Path.Join(basePath, missingPart);
            }

            basePath = match;
        }

        return basePath;
    }

    private static string? FindEntryIgnoringCase(string directory, string name)
    {
        var hasWildcard = name.AsSpan().IndexOfAny('*', '?') >= 0;
        var entries = hasWildcard
            ? Directory.EnumerateFileSystemEntries(directory)
            : Directory.EnumerateFileSystemEntries(directory, name, CaseInsensitiveEntryOptions);

        return entries.FirstOrDefault(entry => string.Equals(Path.GetFileName(entry), name, StringComparison.OrdinalIgnoreCase));
    }

    // Some packages install read-only files, which Windows refuses to overwrite or delete.
    public static void ClearReadOnly(string path)
    {
        var file = new FileInfo(path);

        if (file is { Exists: true, IsReadOnly: true })
        {
            file.IsReadOnly = false;
        }
    }

    public static void DeleteFile(string path)
    {
        ClearReadOnly(path);
        File.Delete(path);
    }

    public static void MoveIntoPlace(string source, string destination)
    {
        ClearReadOnly(destination);
        File.Move(source, destination, overwrite: true);
    }

    // One folder without read access shouldn't hide everything beside it.
    public static readonly EnumerationOptions AccessibleEntries = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
    };

    public static readonly EnumerationOptions AccessibleEntriesRecursive = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
        MatchCasing = MatchCasing.CaseInsensitive,
    };

    private static byte[] CalculateMd5Hash(string path)
    {
        using var md5 = MD5.Create();
        using var stream = File.OpenRead(path);

        return md5.ComputeHash(stream);
    }

    public static async Task CreateMd5HashFile(string path)
    {
        var hash = CalculateMd5Hash(path);
        var filename = $"{Path.GetFileName(path)}.MD5";

        var directory = Directory.GetParent(path)?.FullName;

        if (directory is null)
        {
            throw new Exception($"could not find parent directory for path {path}");
        }

        var output = Path.Join(directory, filename);

        DeleteFile(output);

        await File.WriteAllBytesAsync(output, hash);
    }

    public static string GetLoggingPath()
    {
        return Path.Join(GetConfigurationFolder(), "logs");
    }

    public static readonly string CacheOutputPath = Path.Join(GetConfigurationFolder(), "xml-cache");

    public static readonly string PackageCachePath = Path.Join(GetConfigurationFolder(), "package-cache");

    public static string GetAssetCachePath(string path, bool isBin)
    {
        var renamedOutput = isBin ? AppendXmlExtension(path) : RemoveXmlExtension(path);

        // A file extracted from an archive is already in the cache, and its output goes beside it rather than into
        // a copy of the cache's own path nested inside the cache.
        var isInCache = renamedOutput.StartsWith(CacheOutputPath + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        var flattened = isInCache ? renamedOutput[CacheOutputPath.Length..] : GetCacheRelativePath(renamedOutput);

        var outputPath = Path.Join(CacheOutputPath, flattened);
        var parentDir = Directory.GetParent(outputPath)?.FullName;

        DirectoryException.ThrowIfNotExists(parentDir);
        Directory.CreateDirectory(parentDir);

        return outputPath;
    }

    public const string ArchivePathPreserveSuffix = "__RFAP__";

    public static string GetArchiveCachePath(string path)
    {
        var isArchive = path.EndsWith(".ap", StringComparison.OrdinalIgnoreCase);
        var renamedOutput = isArchive ? path[..^".ap".Length] + ArchivePathPreserveSuffix : path;
        var flattened = GetCacheRelativePath(renamedOutput);

        var outputPath = Path.Join(CacheOutputPath, flattened);
        var parentDir = Directory.GetParent(outputPath)?.FullName;

        DirectoryException.ThrowIfNotExists(parentDir);
        Directory.CreateDirectory(parentDir);

        return outputPath;
    }

    private static string AppendXmlExtension(string path)
    {
        var isBinary = path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase);

        return isBinary ? path + ".xml" : path;
    }

    private static string RemoveXmlExtension(string path)
    {
        var isBinaryXml = path.EndsWith(".bin.xml", StringComparison.OrdinalIgnoreCase);

        return isBinaryXml ? path[..^".xml".Length] : path;
    }

    // A path outside the game folder keeps its full path under the cache, without the drive or root it starts with.
    private static string GetCacheRelativePath(string path)
    {
        var gameDirectory = Path.TrimEndingDirectorySeparator(GetGameDirectory());
        var isInGameDirectory = gameDirectory.Length > 0
            && path.StartsWith(gameDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        if (isInGameDirectory)
        {
            return path[gameDirectory.Length..];
        }

        var root = Path.GetPathRoot(path) ?? string.Empty;

        return path[root.Length..];
    }

    // Archive names are matched ignoring case, since Linux file systems would otherwise miss "Main.AP".
    public static IEnumerable<string> EnumerateArchives(string directory, bool recursive = false)
    {
        var options = new EnumerationOptions
        {
            MatchCasing = MatchCasing.CaseInsensitive,
            RecurseSubdirectories = recursive,
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
        };

        return Directory.EnumerateFiles(directory, "*.ap", options);
    }

    public static List<DirectoryInfo> GetAssetProviders()
    {
        return Directory
            .EnumerateDirectories(GetAssetsDirectory(), "*", AccessibleEntries)
            .ToDirectoryInfoList();

    }

    public static List<DirectoryInfo> GetAssetProviderProducts(string provider)
    {
        var directory = Path.Join(GetAssetsDirectory(), provider);

        if (!Exists(directory))
        {
            throw new DirectoryNotFoundException($"Directory {directory} not found");
        }

        return Directory.EnumerateDirectories(directory, "*", AccessibleEntries)
            .ToDirectoryInfoList();
    }
}
