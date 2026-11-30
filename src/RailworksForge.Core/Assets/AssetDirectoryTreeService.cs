using System.Collections.ObjectModel;

using RailworksForge.Core.Content;

namespace RailworksForge.Core.Assets;

public class AssetDirectoryTreeService(IContentOriginService origins) : IAssetDirectoryTreeService
{
    private ObservableCollection<BrowserDirectory> _directoryTree = [];
    private readonly Lock _lock = new();
    private Task? _loadTask;

    public ObservableCollection<BrowserDirectory> GetDirectoryTree()
    {
        return _directoryTree;
    }

    public void Invalidate()
    {
        lock (_lock)
        {
            _loadTask = null;
        }
    }

    public Task LoadDirectoryTree()
    {
        lock (_lock)
        {
            if (_loadTask is null || _loadTask.IsFaulted || _loadTask.IsCanceled)
            {
                _loadTask = Task.Run(() =>
                {
                    var directories = BrowserDirectory.ViewAllBrowser(origins);

                    _directoryTree = new ObservableCollection<BrowserDirectory>(directories);
                });
            }

            return _loadTask;
        }
    }
}
