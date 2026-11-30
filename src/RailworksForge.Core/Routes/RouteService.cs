using System.Xml.Linq;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Packaging;
using RailworksForge.Xml;

using Serilog;

namespace RailworksForge.Core.Routes;

public class RouteService : IRouteService
{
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
        var document = await GetPropertiesDocument(route);

        details.Write(document);
        route.CreateBackup();

        await RouteWriter.WritePropertiesDocument(route, document);

        InvalidateRoutes();

        return route with { Name = details.Name.DisplayText };
    }

    private static async Task<IDocument> GetPropertiesDocument(Route route)
    {
        var document = await route.GetRoutePropertiesDocument();

        return document ?? throw new Exception($"could not read the route properties for {route.Name}");
    }

    private static List<Route> ReadRoutes()
    {
        var baseDir = Paths.GetRoutesDirectory();
        var routeFiles = Directory
            .EnumerateFiles(baseDir, "*",  new EnumerationOptions
            {
                RecurseSubdirectories = true,
                MaxRecursionDepth = 1,
            })
            .Where(file => file.EndsWith("RouteProperties.xml") || file.EndsWith("MainContent.ap"))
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
                if (pair.Value.FirstOrDefault(p => p.EndsWith(".xml")) is {} xml)
                {
                    return xml;
                }

                return pair.Value.First();
            })
            .ToList();

        return ReadRouteFiles(routeFiles);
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
            return Path.GetExtension(path) switch
            {
                ".xml" => ReadRouteFile(path),
                ".ap" => ReadCompressedRouteFile(path),
                _ => throw new Exception("unrecognised route extension"),
            };
        }
        catch (Exception e)
        {
            Log.Warning(e, "Skipping route that could not be read at {Path}", path);

            return null;
        }
    }

    private static Route ReadRouteFile(string path)
    {
        using var file = File.OpenRead(path);
        var doc = XmlDocuments.Parse(file);

        return ReadRouteProperties(path, doc);
    }

    private static Route ReadCompressedRouteFile(string path)
    {
        var fileContent = Archives.GetTextFileContentFromPath(path, "/RouteProperties.xml");
        var doc = XmlDocuments.Parse(fileContent);

        return ReadRouteProperties(path, doc);
    }

    private static Route ReadRouteProperties(string path, XDocument doc)
    {
        var root = doc.Root ?? throw new InvalidDataException($"route properties at {path} have no root element");
        var id = Directory.GetParent(path)?.Name ?? string.Empty;
        var name = root.SelectLocalisedStringContent("DisplayName");
        var directoryPath = Directory.GetParent(path)?.FullName ?? string.Empty;
        var workshopId = root.ReadUnsignedLong("WorkshopId");

        return new Route
        {
            Id = id,
            Name = name,
            RoutePropertiesPath = path,
            DirectoryPath = directoryPath,
            PackagingType = path.EndsWith(".xml") ? PackagingType.Unpacked : PackagingType.Packed,
            WorkshopId = workshopId,
        };
    }
}
