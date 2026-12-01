using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;

namespace RailworksForge.Core.Tests;

public class RouteAssetCheckServiceTests : IDisposable
{
    private readonly DirectoryInfo _routeDirectory = Directory.CreateTempSubdirectory("railworks-route-");
    private readonly DirectoryInfo _assetsDirectory = Directory.CreateTempSubdirectory("railworks-assets-");

    public void Dispose()
    {
        Paths.OverrideAssetsDirectory(null);
        Cache.ClearAcquisitionStates();
        _routeDirectory.Delete(recursive: true);
        _assetsDirectory.Delete(recursive: true);
    }

    [Fact]
    public void GetRouteArchives_ReadsEveryTopLevelArchiveWithMainContentFirst()
    {
        CreateFile("Addon.ap");
        CreateFile("maincontent.ap");
        CreateFile("Extra.ap");
        CreateFile("Scenery/Nested.ap");

        var archives = RouteAssetCheckService
            .GetRouteArchives(_routeDirectory.FullName)
            .Select(Path.GetFileName);

        Assert.Equal(["maincontent.ap", "Addon.ap", "Extra.ap"], archives);
    }

    [Fact]
    public void GetRouteArchives_ReturnsNothingForMissingRouteDirectory()
    {
        var missing = Path.Join(_routeDirectory.FullName, "Missing");

        Assert.Empty(RouteAssetCheckService.GetRouteArchives(missing));
    }

    [Theory]
    [InlineData("Scenery/+000001+000002.bin", true)]
    [InlineData("scenery/Sub/Tile.BIN", true)]
    [InlineData("Networks/Tracks.bin", true)]
    [InlineData("Networks/Track Tiles/+000001+000002.bin", false)]
    [InlineData("Scenery/Tile.xml", false)]
    [InlineData("Scenarios/Scenario.bin", false)]
    public void IsRouteBinaryEntry_SelectsSceneryAndTopLevelNetworkBinaries(string entryPath, bool expected)
    {
        Assert.Equal(expected, RouteAssetCheckService.IsRouteBinaryEntry(entryPath));
    }

    [Fact]
    public async Task CheckAssets_ForgetsAcquisitionStatesFromEarlierChecks()
    {
        const string staleKey = "provider/product/scenery/stale.bin";
        var route = new Route
        {
            Id = _routeDirectory.Name,
            Name = "Empty Route",
            RoutePropertiesPath = Path.Join(_routeDirectory.FullName, "RouteProperties.xml"),
            DirectoryPath = _routeDirectory.FullName,
            PackagingType = PackagingType.Unpacked,
        };

        Cache.BlueprintAcquisitionStates[staleKey] = AcquisitionState.Missing;

        var service = new RouteAssetCheckService();

        await service.CheckAssets(route, new Progress<AssetCheckProgress>(), CancellationToken.None);

        Assert.False(Cache.BlueprintAcquisitionStates.ContainsKey(staleKey));
    }

    [Fact]
    public void GetMissingAssets_SplitsUninstalledProductsFromMissingFiles()
    {
        Paths.OverrideAssetsDirectory(_assetsDirectory.FullName);
        Cache.ClearAcquisitionStates();
        CreateAssetFile("RSC/Installed/Scenery/Found.bin");

        List<BlueprintPlacement> placements =
        [
            Placement("RSC", "Installed", @"Scenery\Found.xml", 4),
            Placement("RSC", "Installed", @"Scenery\Gone.xml", 2),
            Placement("rsc", "installed", @"Scenery\Also.xml", 1),
            Placement("DTG", "Absent", @"Scenery\Station.xml", 3),
        ];

        var missing = RouteAssetCheckService.GetMissingAssets(
            placements,
            new Progress<AssetCheckProgress>(),
            CancellationToken.None);

        var summary = missing
            .Select(asset => (asset.Blueprint.BlueprintId, asset.Reason, asset.RouteFileCount))
            .ToList();

        (string, MissingAssetReason, int)[] expected =
        [
            (@"Scenery\Station.xml", MissingAssetReason.ProductNotInstalled, 3),
            (@"Scenery\Also.xml", MissingAssetReason.FileMissing, 1),
            (@"Scenery\Gone.xml", MissingAssetReason.FileMissing, 2),
        ];

        Assert.Equal(expected, summary);
    }

    [Fact]
    public void GetMissingAssets_TreatsABlueprintWithoutAProductAsNotInstalled()
    {
        Paths.OverrideAssetsDirectory(_assetsDirectory.FullName);
        Cache.ClearAcquisitionStates();

        List<BlueprintPlacement> placements = [Placement("", "", @"Scenery\Orphan.xml", 1)];

        var missing = RouteAssetCheckService.GetMissingAssets(
            placements,
            new Progress<AssetCheckProgress>(),
            CancellationToken.None);

        Assert.Equal(MissingAssetReason.ProductNotInstalled, Assert.Single(missing).Reason);
    }

    private static BlueprintPlacement Placement(string provider, string product, string blueprintId, int routeFileCount)
    {
        var blueprint = new Blueprint
        {
            BlueprintSetIdProvider = provider,
            BlueprintSetIdProduct = product,
            BlueprintId = blueprintId,
        };

        return new BlueprintPlacement(blueprint, routeFileCount);
    }

    private void CreateAssetFile(string relativePath)
    {
        var path = Path.Join(_assetsDirectory.FullName, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
    }

    private void CreateFile(string relativePath)
    {
        var path = Path.Join(_routeDirectory.FullName, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
    }
}
