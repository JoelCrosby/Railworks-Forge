using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;

namespace RailworksForge.Core.Tests;

public class RouteAssetCheckServiceTests : IDisposable
{
    private readonly DirectoryInfo _routeDirectory = Directory.CreateTempSubdirectory("railworks-route-");

    public void Dispose()
    {
        _routeDirectory.Delete(recursive: true);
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
    public async Task FindMissingAssets_ForgetsAcquisitionStatesFromEarlierChecks()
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

        await new RouteAssetCheckService().FindMissingAssets(route, new Progress<AssetCheckProgress>(), CancellationToken.None);

        Assert.False(Cache.BlueprintAcquisitionStates.ContainsKey(staleKey));
    }

    private void CreateFile(string relativePath)
    {
        var path = Path.Join(_routeDirectory.FullName, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
    }
}
