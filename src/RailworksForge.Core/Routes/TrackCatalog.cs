using System.Collections.Concurrent;

namespace RailworksForge.Core.Routes;

// Shares product track loads between the rows of one replace tracks dialog, so choosing the same product for
// several route tracks reads its blueprints once. A row that stops waiting does not cancel a load others share.
public sealed class TrackCatalog(ITrackService tracks) : IDisposable
{
    private readonly CancellationTokenSource _lifetime = new ();

    private readonly ConcurrentDictionary<(string Provider, string Product), Lazy<Task<ProductTracks>>> _loads = new ();

    public List<string> GetProducts(string provider)
    {
        return tracks.GetProducts(provider);
    }

    public Task<ProductTracks> GetTracks(string provider, string product, CancellationToken cancellationToken)
    {
        var key = (provider, product);
        var load = _loads.GetOrAdd(key, static (key, catalog) => new Lazy<Task<ProductTracks>>(() => catalog.Load(key)), this);

        return load.Value.WaitAsync(cancellationToken);
    }

    private async Task<ProductTracks> Load((string Provider, string Product) key)
    {
        try
        {
            var loaded = await tracks.GetTracks(key.Provider, key.Product, _lifetime.Token);

            // Blueprints that could not be read may read on a later try, so the product is not kept.
            if (loaded.UnreadableCount > 0)
            {
                _loads.TryRemove(key, out _);
            }

            return loaded;
        }
        catch
        {
            // A failed or cancelled load is not kept, so choosing the product again retries it.
            _loads.TryRemove(key, out _);

            throw;
        }
    }

    // The source is cancelled but not disposed, so a row that asks after the dialog closes gets a cancelled load
    // rather than an ObjectDisposedException. It has no timer, so there is nothing for Dispose to release.
    public void Dispose()
    {
        _lifetime.Cancel();
    }
}
