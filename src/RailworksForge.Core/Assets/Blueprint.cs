using System.Diagnostics;

using AngleSharp.Dom;

using RailworksForge.Core.Common;
using RailworksForge.Core.Extensions;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Serialization;

using Serilog;

namespace RailworksForge.Core.Assets;

[DebuggerDisplay("{BlueprintSetIdProvider}/{BlueprintSetIdProduct}/{BlueprintId}")]
public class Blueprint
{
    public required string BlueprintSetIdProvider { get; init; }

    public required string BlueprintSetIdProduct { get; init; }

    public required string BlueprintId { get; init; }

    public override bool Equals(object? other) => this.Equals(other as Blueprint);

    private bool Equals(Blueprint? other)
    {
        if (other is null)
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (this.GetType() != other.GetType())
        {
            return false;
        }

        return BlueprintId == other.BlueprintId &&
               BlueprintSetIdProvider == other.BlueprintSetIdProvider &&
               BlueprintSetIdProduct == other.BlueprintSetIdProduct;
    }

    public override int GetHashCode()
    {
        return (BlueprintId, BlueprintSetIdProvider, BlueprintSetIdProduct).GetHashCode();
    }

    public AcquisitionState AcquisitionState => GetAcquisitionState();

    public string RelativeBinaryPath => ToBinaryExtension(AgnosticBlueprintIdPath);

    public string BinaryPath => Path.Join(ProductPath, BlueprintIdPath);

    public string? BinaryDirectoryPath => Path.GetDirectoryName(BinaryPath);

    public string ProductPath => Path.Join(Paths.GetAssetsDirectory(), BlueprintSetIdProvider, BlueprintSetIdProduct);

    public string BlueprintIdPath => ToBinaryExtension(BlueprintId.Replace('\\', '/'));

    public string GetNearestExistingDirectory()
    {
        var assetsDirectory = Paths.GetAssetsDirectory();
        var productDirectory = Paths.GetActualPathFromInsensitive(ProductDirectory);
        var providerDirectory = Paths.GetActualPathFromInsensitive(Path.Join(assetsDirectory, BlueprintSetIdProvider));

        return productDirectory ?? providerDirectory ?? assetsDirectory;
    }

    public async Task<IDocument> GetXmlDocument(bool force = false)
    {
        // Paths.Exists ignores case, so the binary is opened by its casing on disk rather than the expected one.
        if (Paths.GetActualPathFromInsensitive(BlueprintBinaryPath) is { } binaryPath)
        {
            var converted = await Serz.Convert(binaryPath, force: force);

            return await ParseXmlFile(converted.OutputPath);
        }

        var productDirectory = Paths.GetActualPathFromInsensitive(ProductDirectory);

        if (productDirectory is null)
        {
            throw new Exception($"unable to get blueprint xml for path {BlueprintBinaryPath}, product is not installed");
        }

        foreach (var archive in GetProductArchives(productDirectory))
        {
            var entryPath = Archives.FindProductEntry(productDirectory, archive, RelativeBinaryPath);

            if (entryPath is not null && Archives.ExtractFileContentFromPath(archive, entryPath, ArchivedBinaryCachePath))
            {
                var result = await Serz.Convert(ArchivedBinaryCachePath);

                return await ParseXmlFile(result.OutputPath);
            }
        }

        throw new Exception($"unable to get blueprint xml for path {BlueprintBinaryPath}");
    }

    // The blueprint's binary as it is, loose or from the product's archives, for readers that need no XML. Null
    // when neither has it.
    internal byte[]? ReadBinary()
    {
        if (Paths.GetActualPathFromInsensitive(BlueprintBinaryPath) is {} path)
        {
            return File.ReadAllBytes(path);
        }

        if (Paths.GetActualPathFromInsensitive(ProductDirectory) is not {} productDirectory)
        {
            return null;
        }

        foreach (var archive in GetProductArchives(productDirectory))
        {
            var entryPath = Archives.FindProductEntry(productDirectory, archive, RelativeBinaryPath);

            if (entryPath is not null && Archives.ReadFileBytes(archive, entryPath) is {} data)
            {
                return data;
            }
        }

        return null;
    }

    private static List<string> GetProductArchives(string productDirectory)
    {
        return Cache.ProductArchives.GetOrAdd(
            productDirectory,
            static directory => Paths.EnumerateArchives(directory, recursive: true).ToList());
    }

    // Blueprint ids name the .xml source, while the game ships the converted .bin.
    private static string ToBinaryExtension(string path)
    {
        var isXml = path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);

        return isXml ? path[..^".xml".Length] + ".bin" : path;
    }

    private static async Task<IDocument> ParseXmlFile(string path)
    {
        await using var file = File.OpenRead(path);

        return await XmlParser.ParseDocumentAsync(file);
    }

    // Keyed by provider and product as well, since different products commonly ship the same relative path.
    private string ArchivedBinaryCachePath => Path.Join(
        Paths.CacheOutputPath,
        "archived-blueprints",
        BlueprintSetIdProvider,
        BlueprintSetIdProduct,
        RelativeBinaryPath
    );

    private string AcquisitionCacheKey => Path
        .Join(BlueprintSetIdProvider, BlueprintSetIdProduct, RelativeBinaryPath)
        .NormalisePath();

    private string ProductDirectory => Path.Join(
        Paths.GetAssetsDirectory(),
        BlueprintSetIdProvider,
        BlueprintSetIdProduct
    );

    private string AgnosticBlueprintIdPath => BlueprintId.Replace('\\', Path.DirectorySeparatorChar);

    private string BlueprintBinaryPath => Path.Join(ProductDirectory, RelativeBinaryPath);

    private string BlueprintXmlPath => Path.Join(ProductDirectory, AgnosticBlueprintIdPath);

    private AcquisitionState GetAcquisitionState()
    {
        if (Cache.BlueprintAcquisitionStates.GetValueOrDefault(AcquisitionCacheKey) is {} cached)
        {
            return cached;
        }

        var state = LoadAcquisitionState();

        Cache.BlueprintAcquisitionStates.TryAdd(AcquisitionCacheKey, state);

        return state;
    }

    private static readonly Lock ArchiveLock = new ();

    private AcquisitionState LoadAcquisitionState()
    {
        if (string.IsNullOrEmpty(BlueprintSetIdProvider))
        {
            return AcquisitionState.Missing;
        }

        if (string.IsNullOrEmpty(BlueprintSetIdProduct))
        {
            return AcquisitionState.Missing;
        }

        if (Paths.Exists(BlueprintBinaryPath, Paths.GetAssetsDirectory()))
        {
            return AcquisitionState.Found;
        }

        if (Paths.Exists(BlueprintXmlPath, Paths.GetAssetsDirectory()))
        {
            return AcquisitionState.Found;
        }

        lock (ArchiveLock)
        {
            if (Paths.GetActualPathFromInsensitive(ProductDirectory) is {} actualProductDirectory)
            {
                var archives = GetProductArchives(actualProductDirectory);

                Log.Debug("searching for blueprint {Blueprint} in archives {Archives}", RelativeBinaryPath, archives);

                foreach (var archive in archives)
                {
                    if (Archives.FindProductEntry(actualProductDirectory, archive, RelativeBinaryPath) is not null)
                    {
                        return AcquisitionState.Found;
                    }
                }
            }
        }

        return AcquisitionState.Missing;
    }

    public static Blueprint Parse(ScenarioNode el)
    {
        var blueprintId = el.SelectTextContent("BlueprintID");
        var blueprintSetIdProduct = el.SelectTextContent("iBlueprintLibrary-cBlueprintSetID Product");
        var blueprintSetIdProvider = el.SelectTextContent("iBlueprintLibrary-cBlueprintSetID Provider");

        return new Blueprint
        {
            BlueprintId = blueprintId,
            BlueprintSetIdProduct = blueprintSetIdProduct,
            BlueprintSetIdProvider = blueprintSetIdProvider,
        };
    }

    public static Blueprint FromPath(string path)
    {
        var relative = path
            .Replace(Paths.GetAssetsDirectory(), string.Empty)
            .Replace(Paths.CacheOutputPath, string.Empty);

        var parts = relative
            .Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !p.Contains(Paths.ArchivePathPreserveSuffix))
            .ToArray();

        if (parts.Length < 3)
        {
            throw new Exception($"unable to parse blueprint from path {path}");
        }

        var provider = parts[1];
        var product = parts[2];

        var assetPath = string.Join("\\", parts.Skip(3)).Replace(".bin.xml", ".xml");

        return new Blueprint
        {
            BlueprintSetIdProduct = product,
            BlueprintSetIdProvider = provider,
            BlueprintId = assetPath,
        };
    }
}
