using System.Diagnostics;

using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;
using RailworksForge.Core.Consists;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Serialization;

namespace RailworksForge.Core.Scenarios;

[DebuggerDisplay("{Name}")]
public record Scenario
{
    public required string Id { get; init; }

    public required Route Route { get; init; }

    public required string Name { get; init; }

    public string SearchIndex { get; init; } = string.Empty;

    public string? Description { get; init; }

    public string? Briefing { get; init; }

    public string? StartLocation { get; init; }

    public required string Locomotive { get; init; }

    public required int Duration { get; init; }

    public required int Rating { get; init; }

    public string? Season { get; init; }

    public required string DirectoryPath { get; init; }

    public required string ScenarioPropertiesPath { get; init; }

    public required AssetPath AssetPath { get; init; }

    public List<Consist> Consists { get; init; } = [];

    public IReadOnlyList<ProductId> RequiredProducts { get; init; } = [];

    public PackagingType PackagingType { get; init; }

    public ulong WorkshopId { get; init; }

    // Also set on a loose copy that was extracted from, and still has its original in, the route's archives.
    public ScenarioArchive RouteArchive { get; init; }

    // Kept when the scenario is read from loose files, so a backup can include the archived files they don't replace.
    public ArchivedFolder? ArchivedFolder { get; init; }

    public ScenarioClass ScenarioClass { get; init; }

    public ScenarioPlayerInfo PlayerInfo { get; set; } = ScenarioPlayerInfo.Empty;

    public Consist? PlayerConsist => Consists.FirstOrDefault(consist => consist.PlayerDriver);

    public string CachedDocumentPath => Paths.GetAssetCachePath(BinaryPath, true);

    // A packed scenario only has its own folder once it has been edited or extracted.
    public string BrowsableDirectoryPath => Directory.Exists(DirectoryPath) ? DirectoryPath : Route.DirectoryPath;

    public string BackupDirectory => BackupLocations.ForScenario(Id);

    // Identifies the saved version of the scenario, so buffered edits can tell whether it changed under them.
    public DateTime? SavedVersion => LooseBinaryPath is { } path ? File.GetLastWriteTimeUtc(path) : null;

    private string BinaryPath => Path.Join(DirectoryPath, "Scenario.bin");

    // The loose binary may differ in case from the expected name, so it is read by its casing on disk.
    private string? LooseBinaryPath => Paths.GetActualPathFromInsensitive(BinaryPath);

    // readArchivedDocument lets a caller that already has the archive open parse the entry without reopening it.
    public static Scenario? New(Route route, AssetPath assetPath, Func<IDocument>? readArchivedDocument = null)
    {
        var directoryPath = GetScenarioDirectory(assetPath, out var hasDirectory);
        var path = hasDirectory ? PreferLooseProperties(assetPath, directoryPath) : assetPath;
        var canUseArchivedReader = path.IsArchivePath && readArchivedDocument is not null;
        var doc = canUseArchivedReader ? readArchivedDocument!() : GetPropertiesDocument(path);

        // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
        if (doc.DocumentElement?.FirstElementChild is null) return null;

        var id = doc.SelectTextContent("ID cGUID DevString").Trim();
        var name = doc.SelectLocalisedStringContent("DisplayName");
        var description = doc.SelectLocalisedStringContent("Description");
        var briefing = doc.SelectLocalisedStringContent("Briefing");
        var startLocation = doc.SelectLocalisedStringContent("StartLocation");
        var scenarioClass = doc.SelectTextContent("ScenarioClass");
        var season = ParseSeason(doc.SelectTextContent("Season"));
        var consists = doc.QuerySelectorAll("sDriverFrontEndDetails").Select(Consist.ParseConsist).ToList();
        var locomotive = consists.FirstOrDefault(c => c.PlayerDriver)?.LocomotiveName ?? string.Empty;
        var duration = doc.SelectInteger("DurationMins");
        var rating = doc.SelectInteger("Rating");
        var workshopId = doc.DocumentElement.ReadUnsignedLong("WorkshopId");
        var requiredProducts = ReadRequiredProducts(doc);

        return new Scenario
        {
            Id = id,
            Name = name,
            Description = description,
            Duration = duration,
            Briefing = briefing,
            StartLocation = startLocation,
            Locomotive = locomotive,
            DirectoryPath = directoryPath,
            AssetPath = path,
            ScenarioPropertiesPath = path.Path,
            Consists = consists,
            ScenarioClass = ScenarioClassTypes.Parse(scenarioClass),
            PackagingType = path.IsArchivePath ? PackagingType.Packed : PackagingType.Unpacked,
            Route = route,
            Rating = rating,
            Season = season,
            SearchIndex = name.ToLowerInvariant(),
            WorkshopId = workshopId,
            RequiredProducts = requiredProducts,
            RouteArchive = GetRouteArchive(assetPath),
            ArchivedFolder = GetArchivedFolder(assetPath),
        };
    }

    public Scenario? Refresh()
    {
        var refreshed = New(Route, AssetPath);

        return refreshed is null ? null : refreshed with { RouteArchive = RouteArchive, ArchivedFolder = ArchivedFolder };
    }

    private static List<ProductId> ReadRequiredProducts(IDocument document)
    {
        var products = new List<ProductId>();

        foreach (var set in document.QuerySelectorAll("RequiredSet > iBlueprintLibrary-cBlueprintSetID"))
        {
            var provider = set.SelectTextContent("Provider").Trim();
            var product = set.SelectTextContent("Product").Trim();
            var isNamed = provider.Length > 0 && product.Length > 0;
            var productId = new ProductId { Provider = provider, Product = product };

            if (isNamed && !products.Contains(productId))
            {
                products.Add(productId);
            }
        }

        return products;
    }

    private static ScenarioArchive GetRouteArchive(AssetPath assetPath)
    {
        if (!assetPath.IsArchivePath)
        {
            return ScenarioArchive.None;
        }

        var archiveName = Path.GetFileName(assetPath.Path);
        var isMainContent = archiveName.Equals("MainContent.ap", StringComparison.OrdinalIgnoreCase);

        return isMainContent ? ScenarioArchive.MainContent : ScenarioArchive.Other;
    }

    public void CreateBackup(BackupReason reason)
    {
        if (ArchivedFolder is {} archivedFolder && File.Exists(archivedFolder.ArchivePath))
        {
            BackupFiles.CreateFromDirectory(BackupDirectory, DirectoryPath, archivedFolder, reason);

            return;
        }

        BackupFiles.CreateFromDirectory(BackupDirectory, DirectoryPath, reason);
    }

    private static ArchivedFolder? GetArchivedFolder(AssetPath assetPath)
    {
        if (assetPath is not { IsArchivePath: true, ArchivePath: {} propertiesEntry })
        {
            return null;
        }

        var entryPath = propertiesEntry.Replace('\\', '/');
        var entryPrefix = entryPath[..(entryPath.LastIndexOf('/') + 1)];

        return new ArchivedFolder(assetPath.Path, entryPrefix);
    }

    // Edits to a packed scenario are written as loose files beside the archive, and the game prefers loose files.
    private static AssetPath PreferLooseProperties(AssetPath path, string scenarioDirectory)
    {
        if (!path.IsArchivePath)
        {
            return path;
        }

        var loosePath = Path.Join(scenarioDirectory, "ScenarioProperties.xml");
        var actualLoosePath = Paths.GetActualPathFromInsensitive(loosePath, scenarioDirectory);

        if (actualLoosePath is null)
        {
            return path;
        }

        return new AssetPath { Path = actualLoosePath };
    }

    // hasDirectory is false for a packed scenario whose folder isn't on disk yet, so it can't have loose files.
    private static string GetScenarioDirectory(AssetPath path, out bool hasDirectory)
    {
        var containingDirectory = Path.GetDirectoryName(path.Path) ?? string.Empty;
        hasDirectory = true;

        if (!path.IsArchivePath)
        {
            return containingDirectory;
        }

        var archiveDirectory = Path.GetDirectoryName(path.ArchivePath) ?? string.Empty;
        var scenarioDirectory = Path.Join(containingDirectory, archiveDirectory);

        // The archive's spelling may differ in case from a folder already on disk; reuse that folder rather than
        // creating a sibling.
        var actualScenarioDirectory = Paths.GetActualPathFromInsensitive(scenarioDirectory, containingDirectory);
        hasDirectory = actualScenarioDirectory is not null;

        return actualScenarioDirectory ?? scenarioDirectory;
    }

    private static IDocument GetPropertiesDocument(AssetPath path)
    {
        var isXml = path.Path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);

        // The file may differ in case from the expected name, so it is opened by its casing on disk.
        if (isXml && Paths.GetActualPathFromInsensitive(path.Path) is {} actualPath)
        {
            using var file = File.OpenRead(actualPath);
            return XmlParser.ParseDocument(file);
        }

        if (path.IsArchivePath)
        {
            return GetArchivedPropertiesDocument(path);
        }

        throw new Exception("failed to get properties document");
    }

    // Parsed from the bytes, so the encoding its XML declaration names is honoured.
    private static IDocument GetArchivedPropertiesDocument(AssetPath path)
    {
        var entryPath = path.ArchivePath ?? throw new InvalidOperationException("an archived scenario has no entry path");
        var content = Archives.GetFileBytesFromPath(path.Path, entryPath);
        using var stream = new MemoryStream(content);

        return XmlParser.ParseDocument(stream);
    }

    public async Task<IDocument> GetXmlDocument(bool useCache = true)
    {
        var path = await ConvertBinToXml(useCache);

        return await XmlParser.ParseFileAsync(path);
    }

    public async Task<IDocument> GetPropertiesXmlDocument()
    {
        var text = GetPropertiesText() ?? GetCompressedPropertiesText();

        return await XmlParser.ParseEditableDocumentAsync(text, $"ScenarioProperties.xml for {Name}");
    }

    // Reading the binary directly is much faster than converting it to XML and parsing that.
    public Task<byte[]> ReadBinary(CancellationToken cancellationToken)
    {
        var path = LooseBinaryPath ?? ExtractBinary();

        return File.ReadAllBytesAsync(path, cancellationToken);
    }

    public async Task<string> ConvertBinToXml(bool useCache = true)
    {
        var inputPath = LooseBinaryPath ?? ExtractBinary();
        var result = await Serz.Convert(inputPath, force: !useCache);

        return result.OutputPath;
    }

    public async Task<string> ExportBinToXml()
    {
        var inputPath = LooseBinaryPath ?? ExtractBinary();
        var result = await Serz.Convert(inputPath, force: true);

        var filename = Path.GetFileName(result.OutputPath);
        var destination = Path.Join(DirectoryPath, filename);

        Directory.CreateDirectory(DirectoryPath);

        Paths.ClearReadOnly(destination);
        File.Copy(result.OutputPath, destination, overwrite: true);

        return destination;
    }

    // Extracted into the cache: a loose Scenario.bin in the route folder would override the archived scenario, so
    // the game would stop picking up updates to the route for a scenario that was only opened.
    private string ExtractBinary()
    {
        var archivePath = PackagingType is PackagingType.Packed ? AssetPath.Path : Route.MainContentArchivePath;

        if (!Paths.Exists(archivePath))
        {
            throw new FileNotFoundException($"could not find a Scenario.bin or archive for scenario {Name}");
        }

        var entryPath = $"Scenarios/{Id}/Scenario.bin";
        var cachedBinaryPath = Paths.GetAssetCachePath(BinaryPath, false);
        var extracted = Archives.ExtractFileContentFromPath(archivePath, entryPath, cachedBinaryPath);

        if (!extracted)
        {
            throw new FileNotFoundException($"could not find {entryPath} in {archivePath}");
        }

        return cachedBinaryPath;
    }

    private string? GetPropertiesText()
    {
        var idealPath = Path.Join(DirectoryPath, "ScenarioProperties.xml");
        var path = File.Exists(idealPath) ? idealPath : Paths.GetActualPathFromInsensitive(idealPath);

        if (path is null) return null;

        return File.ReadAllText(path);
    }

    private string GetCompressedPropertiesText()
    {
        if (AssetPath is { IsArchivePath: true, ArchivePath: { } archivePath })
        {
            return Archives.TryGetTextFileContentFromPath(AssetPath.Path, archivePath)
                ?? throw new Exception("could not find compressed scenario properties file");
        }

        var entryPath = $"Scenarios/{Id}/ScenarioProperties.xml";

        foreach (var routeArchive in Archives.GetRouteArchives(Route.DirectoryPath))
        {
            var result = Archives.TryGetTextFileContentFromPath(routeArchive, entryPath);

            if (result is not null)
            {
                return result;
            }
        }

        throw new Exception("could not find compressed scenario properties file");
    }

    // Replaces Scenario.bin with the Scenario.bin.xml beside it, the second half of an edit round trip. Held under the
    // scenario's lock, so a page loading the scenario never reads the binary while it is being replaced.
    public async Task<string> ConvertXmlToBin()
    {
        using var scenarioLock = await ScenarioLocks.Acquire(this);

        var path = Paths.GetActualPathFromInsensitive(Path.Join(DirectoryPath, "Scenario.bin.xml"))
            ?? throw new FileNotFoundException("the scenario has no Scenario.bin.xml to convert", "Scenario.bin.xml");
        var result = await Serz.Convert(path, force: true);
        var binaryDestination = Paths.GetWritePath(BinaryPath);

        try
        {
            CreateBackup(BackupReason.FileConversion);
            SerzWriter.Replace(result.OutputPath, binaryDestination, writeHash: true);
        }
        finally
        {
            StagedFiles.TryDelete(result.OutputPath);
        }

        Cache.ClearScenarioCache(this);

        return binaryDestination;
    }

    public static List<ConsistRailVehicle> GetServiceConsistVehicles(IReadOnlyList<ScenarioNode> consistNodes, Consist consist)
    {
        var consistElement = string.IsNullOrEmpty(consist.Id)
            ? consistNodes.ElementAtOrDefault(consist.Index ?? 0)
            : consistNodes.FirstOrDefault(node => node.Id == consist.Id);

        return consistElement?
            .QuerySelectorAll("RailVehicles cOwnedEntity")
            .Select(ParseConsist)
            .ToList() ?? [];
    }

    private static ConsistRailVehicle ParseConsist(ScenarioNode el, int index)
    {
        var consistId = el.Id ?? string.Empty;
        var locomotiveName = el.SelectTextContent("Name");
        var uniqueNumber = el.SelectTextContent("UniqueNumber");
        var blueprintId = el.SelectTextContent("BlueprintID BlueprintID");
        var flipped = el.SelectTextContent("Flipped") == "1";
        var blueprintSetIdProduct = el.SelectTextContent("iBlueprintLibrary-cBlueprintSetID Product");
        var blueprintSetIdProvider = el.SelectTextContent("iBlueprintLibrary-cBlueprintSetID Provider");
        var entityID = el.SelectTextContent("EntityID cGUID DevString");

        return new ConsistRailVehicle
        {
            Id = consistId,
            Index = index,
            EntityID = entityID,
            LocomotiveName = locomotiveName,
            UniqueNumber = uniqueNumber,
            Flipped = flipped,
            BlueprintId = blueprintId,
            BlueprintSetIdProduct = blueprintSetIdProduct,
            BlueprintSetIdProvider = blueprintSetIdProvider,
            SearchIndex = $"{locomotiveName} {uniqueNumber} {blueprintSetIdProduct} {blueprintSetIdProvider} {blueprintId}".ToLowerInvariant(),
        };
    }

    private static string ParseSeason(string code)
    {
        return code switch
        {
            "SEASON_SPRING" => "Spring",
            "SEASON_SUMMER" => "Summer",
            "SEASON_AUTUMN" => "Autumn",
            "SEASON_WINTER" => "Winter",
            _ => string.Empty,
        };
    }

    public virtual bool Equals(Scenario? other)
    {
        return string.Equals(Id, other?.Id, StringComparison.OrdinalIgnoreCase);
    }

    public override int GetHashCode()
    {
        return StringComparer.OrdinalIgnoreCase.GetHashCode(Id);
    }

    public void SetPlayerInfo(ScenarioPlayerInfo playerInfo)
    {
        PlayerInfo = playerInfo;
    }
}
