using System.Xml;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Packaging;
using RailworksForge.Xml;

using Serilog;

namespace RailworksForge.Core.Routes;

public class RouteService : IRouteService
{
    // Each route's own files, one folder down. As with every other listing, a folder without read access is skipped
    // and hidden files are kept.
    private static readonly EnumerationOptions RouteFolderFiles = new()
    {
        RecurseSubdirectories = true,
        MaxRecursionDepth = 1,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
    };

    private readonly Lock _routesLock = new();
    private Task<List<Route>>? _routes;

    public event Action? RoutesInvalidated;

    public void InvalidateRoutes()
    {
        lock (_routesLock)
        {
            _routes = null;
        }

        RoutesInvalidated?.Invoke();
    }

    public Task<List<Route>> GetRoutes()
    {
        lock (_routesLock)
        {
            var needsLoad = _routes is null || _routes.IsFaulted || _routes.IsCanceled;

            if (needsLoad)
            {
                _routes = Task.Run(ReadRoutes);
            }

            return _routes!;
        }
    }

    public async Task<RouteDetails> GetDetails(Route route)
    {
        var document = await GetPropertiesDocument(route);

        return RouteDetails.Read(document);
    }

    public async Task<Route> UpdateDetails(Route route, RouteDetails details)
    {
        using var routeLock = await RouteLocks.Acquire(route);

        var document = await GetPropertiesDocument(route);

        XmlParser.ThrowIfMalformed(document);

        details.Write(document);
        route.CreateBackup(BackupReason.RouteDetails);

        await RouteWriter.WritePropertiesDocument(route, document);

        InvalidateRoutes();

        return route with { Name = details.Name.DisplayText };
    }

    public bool HasReplacedImage(Route route)
    {
        return RouteImageWriter.HasReplacedImage(route);
    }

    public async Task UpdateImage(Route route, byte[] image, CancellationToken cancellationToken = default)
    {
        using var routeLock = await RouteLocks.Acquire(route, cancellationToken);

        await RouteImageWriter.WriteImage(route, image, cancellationToken);
    }

    public async Task RestoreOriginalImage(Route route, CancellationToken cancellationToken = default)
    {
        using var routeLock = await RouteLocks.Acquire(route, cancellationToken);

        await RouteImageWriter.RestoreOriginalImage(route, cancellationToken);
    }

    public List<BackupArchive> GetBackups(Route route)
    {
        return BackupFiles.List(route.BackupDirectory);
    }

    // The files the backup will replace are backed up first, so a restore can itself be undone.
    public async Task<Route> RestoreBackup(Route route, BackupArchive backup, CancellationToken cancellationToken)
    {
        using var routeLock = await RouteLocks.Acquire(route, cancellationToken);

        var replacedFiles = BackupFiles.GetTargetPaths(backup, route.DirectoryPath);

        route.CreateBackup(replacedFiles, BackupReason.BeforeRestore);

        await BackupFiles.Restore(backup, route.DirectoryPath, cancellationToken);

        InvalidateRoutes();

        var details = await GetDetails(route);

        return route with { Name = details.Name.DisplayText };
    }

    private static async Task<IDocument> GetPropertiesDocument(Route route)
    {
        var document = await route.GetRoutePropertiesDocument();

        return document ?? throw new Exception($"could not read the route properties for {route.Name}");
    }

    private static List<Route> ReadRoutes()
    {
        Paths.ThrowIfNoGameDirectory();

        var baseDir = Paths.GetRoutesDirectory();

        if (!Directory.Exists(baseDir))
        {
            Log.Warning("The game has no routes folder at {Path}", baseDir);

            return [];
        }

        var routeFiles = Directory
            .EnumerateFiles(baseDir, "*", RouteFolderFiles)
            .Where(IsRouteFile)
            .Aggregate(new Dictionary<string, List<string>>(), (acc, route) =>
            {
                var dir = Path.GetDirectoryName(route);

                if (dir is null)
                {
                    throw new Exception($"could not get dirname for route path {route}");
                }

                if (acc.TryGetValue(dir, out var value))
                {
                    value.Add(route);
                }
                else
                {
                    acc.Add(dir, [route]);
                }

                return acc;
            })
            .Select(pair =>
            {
                if (pair.Value.FirstOrDefault(IsXmlFile) is {} xml)
                {
                    return xml;
                }

                return pair.Value.First();
            })
            .ToList();

        return ReadRouteFiles(routeFiles);
    }

    private static bool IsRouteFile(string path)
    {
        var fileName = Path.GetFileName(path);
        var isProperties = string.Equals(fileName, "RouteProperties.xml", StringComparison.OrdinalIgnoreCase);
        var isMainArchive = string.Equals(fileName, "MainContent.ap", StringComparison.OrdinalIgnoreCase);

        return isProperties || isMainArchive;
    }

    private static bool IsXmlFile(string path)
    {
        return path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
    }

    // Each route is parsed on its own, so they are read in parallel; most of the time is spent parsing.
    private static List<Route> ReadRouteFiles(List<string> routeFiles)
    {
        return routeFiles
            .AsParallel()
            .Select(TryReadRouteFile)
            .OfType<Route>()
            .ToHashSet()
            .OrderBy(route => route.Name)
            .ToList();
    }

    private static Route? TryReadRouteFile(string path)
    {
        try
        {
            return IsXmlFile(path) ? ReadRouteFile(path) : ReadCompressedRouteFile(path);
        }
        catch (Exception e)
        {
            Log.Warning(e, "Skipping route that could not be read at {Path}", path);

            return null;
        }
    }

    private static Route ReadRouteFile(string path)
    {
        var text = File.ReadAllText(path);

        return ReadRouteProperties(path, text);
    }

    private static Route ReadCompressedRouteFile(string path)
    {
        var text = Archives.GetTextFileContentFromPath(path, "/RouteProperties.xml");

        return ReadRouteProperties(path, text);
    }

    private static Route ReadRouteProperties(string path, string text)
    {
        var id = Directory.GetParent(path)?.Name ?? string.Empty;
        var (name, workshopId) = ReadListedFields(text);
        var directoryPath = Directory.GetParent(path)?.FullName ?? string.Empty;

        return new Route
        {
            Id = id,
            Name = name,
            RoutePropertiesPath = path,
            DirectoryPath = directoryPath,
            PackagingType = IsXmlFile(path) ? PackagingType.Unpacked : PackagingType.Packed,
            WorkshopId = workshopId,
        };
    }

    // AngleSharp recovers what it can from a malformed file, so such a route stays listed as it was before.
    private static (string Name, ulong WorkshopId) ReadListedFields(string text)
    {
        try
        {
            var root = XmlDocuments.Parse(text).Root ?? throw new XmlException("route properties have no root element");

            return (root.SelectLocalisedStringContent("DisplayName"), root.ReadUnsignedLong("WorkshopId"));
        }
        catch (XmlException)
        {
            var document = XmlParser.ParseDocument(text);
            var name = document.SelectLocalisedStringContent("DisplayName");
            var workshopId = document.DocumentElement.ReadUnsignedLong("WorkshopId");

            return (name, workshopId);
        }
    }
}
