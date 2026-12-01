using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Routes;

namespace RailworksForge.Core.Packaging;

public class PackageInstallService(IAssetDirectoryTreeService directoryTree, IRouteService routes) : IPackageInstallService
{
    private static readonly TimeSpan ResultDisplayTime = TimeSpan.FromSeconds(2);

    // Raised on the installing thread once installed assets are visible to fresh lookups.
    public event Action? Installed;

    public async Task Install(IReadOnlyList<string> packagePaths, IProgress<InstallProgress> progress)
    {
        var packager = new Packager();

        try
        {
            foreach (var packagePath in packagePaths)
            {
                await packager.InstallPackage(packagePath, progress);
            }
        }
        finally
        {
            // A failed install can still have written some files, so caches are dropped either way.
            Cache.ClearAssetCaches();
            directoryTree.Invalidate();
            routes.InvalidateRoutes();
            Installed?.Invoke();
        }

        // After the caches are refreshed, and once for the whole batch, so the last package's result can be read
        // before the progress bar clears.
        await Task.Delay(ResultDisplayTime).ConfigureAwait(false);
    }
}
