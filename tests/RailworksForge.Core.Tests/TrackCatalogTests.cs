using RailworksForge.Core.Assets;
using RailworksForge.Core.Routes;

namespace RailworksForge.Core.Tests;

public sealed class TrackCatalogTests
{
    private readonly FakeTrackService _tracks = new();

    [Fact]
    public async Task GetTracks_LoadsEachProductOnceForEveryRow()
    {
        using var catalog = new TrackCatalog(_tracks);

        var first = catalog.GetTracks("Kuju", "RailSimulator", CancellationToken.None);
        var second = catalog.GetTracks("Kuju", "RailSimulator", CancellationToken.None);
        _tracks.Release.SetResult(new ProductTracks([Track()], 0));

        Assert.Same(await first, await second);
        Assert.Equal(1, _tracks.Loads);
    }

    [Fact]
    public async Task GetTracks_KeepsLoadingWhenOneRowStopsWaiting()
    {
        using var catalog = new TrackCatalog(_tracks);
        using var stopped = new CancellationTokenSource();

        var abandoned = catalog.GetTracks("Kuju", "RailSimulator", stopped.Token);
        var waiting = catalog.GetTracks("Kuju", "RailSimulator", CancellationToken.None);
        await stopped.CancelAsync();
        _tracks.Release.SetResult(new ProductTracks([Track()], 0));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);
        Assert.Single((await waiting).Tracks);
        Assert.False(_tracks.LastToken.IsCancellationRequested);
    }

    [Fact]
    public async Task GetTracks_RetriesAProductWhoseLoadFailed()
    {
        using var catalog = new TrackCatalog(_tracks);
        _tracks.Release.SetException(new IOException("unreadable"));

        await Assert.ThrowsAsync<IOException>(() => catalog.GetTracks("Kuju", "RailSimulator", CancellationToken.None));

        _tracks.Release = new TaskCompletionSource<ProductTracks>();
        _tracks.Release.SetResult(new ProductTracks([Track()], 0));

        Assert.Single((await catalog.GetTracks("Kuju", "RailSimulator", CancellationToken.None)).Tracks);
        Assert.Equal(2, _tracks.Loads);
    }

    [Fact]
    public async Task GetTracks_ReadsAProductAgainWhenSomeBlueprintsCouldNotBeRead()
    {
        using var catalog = new TrackCatalog(_tracks);
        _tracks.Release.SetResult(new ProductTracks([Track()], 2));

        await catalog.GetTracks("Kuju", "RailSimulator", CancellationToken.None);
        await catalog.GetTracks("Kuju", "RailSimulator", CancellationToken.None);

        Assert.Equal(2, _tracks.Loads);
    }

    [Fact]
    public void Dispose_CancelsLoadsInProgress()
    {
        var catalog = new TrackCatalog(_tracks);
        _ = catalog.GetTracks("Kuju", "RailSimulator", CancellationToken.None);

        catalog.Dispose();

        Assert.True(_tracks.LastToken.IsCancellationRequested);
    }

    private static Track Track()
    {
        return new Track
        {
            Name = "Concrete sleepers",
            Blueprint = new Blueprint
            {
                BlueprintSetIdProvider = "Kuju",
                BlueprintSetIdProduct = "RailSimulator",
                BlueprintId = @"RailNetwork\Track\Concrete.xml",
            },
        };
    }

    private sealed class FakeTrackService : ITrackService
    {
        public TaskCompletionSource<ProductTracks> Release { get; set; } = new();

        public int Loads { get; private set; }

        public CancellationToken LastToken { get; private set; }

        public Task<ProductTracks> GetTracks(string providerName, string productName, CancellationToken cancellationToken)
        {
            Loads++;
            LastToken = cancellationToken;

            return Release.Task;
        }

        public Task ReplaceTracks(Route route, ReplaceTracksRequest request) => throw new NotSupportedException();

        public Task<List<TrackBlueprint>> GetRouteTrackBlueprints(
            Route route,
            IProgress<RouteTrackProgress> progress,
            CancellationToken cancellationToken) => throw new NotSupportedException();

        public List<string> GetProviders() => throw new NotSupportedException();

        public List<string> GetProducts(string provider) => throw new NotSupportedException();
    }
}
