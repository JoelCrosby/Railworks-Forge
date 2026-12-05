using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Routes;

namespace RailworksForge.Core.Packaging;

public class PackageInstallService(IAssetDirectoryTreeService directoryTree, IRouteService routes) : IPackageInstallService
{
    private static readonly TimeSpan ResultDisplayTime = TimeSpan.FromSeconds(2);

    // Raised on the working thread once installed or removed assets are visible to fresh lookups.
    public event Action? ContentChanged;

    public async Task<List<PackagePreview>> Preview(
        IReadOnlyList<string> packagePaths,
        CancellationToken cancellationToken)
    {
        var previews = new List<PackagePreview>();

        foreach (var packagePath in packagePaths)
        {
            previews.Add(await Packager.Preview(packagePath, cancellationToken));
        }

        return previews;
    }

    public async Task Install(
        IReadOnlyList<string> packagePaths,
        bool backUpReplacedFiles,
        IProgress<InstallProgress> progress)
    {
        var packager = new Packager();

        try
        {
            foreach (var packagePath in packagePaths)
            {
                await packager.InstallPackage(packagePath, backUpReplacedFiles, progress);
            }
        }
        finally
        {
            // A failed install can still have written some files, so caches are dropped either way.
            RefreshContent();
        }

        // After the caches are refreshed, and once for the whole batch, so the last package's result can be read
        // before the progress bar clears.
        await Task.Delay(ResultDisplayTime).ConfigureAwait(false);
    }

    public List<InstalledPackage> GetInstalledPackages()
    {
        return InstalledPackages.List();
    }

    public async Task<UninstallResult> Uninstall(
        InstalledPackage package,
        IProgress<InstallProgress> progress,
        CancellationToken cancellationToken)
    {
        progress.Report(StageOf(package, InstallStage.Uninstalling, isLoading: true));

        var result = await UninstallAndRefresh(package, cancellationToken);

        progress.Report(StageOf(package, InstallStage.Uninstalled, isLoading: false) with { UninstallResult = result });

        await Task.Delay(ResultDisplayTime, cancellationToken).ConfigureAwait(false);

        return result;
    }

    // A failed uninstall can still have removed some files, so caches are dropped either way.
    private async Task<UninstallResult> UninstallAndRefresh(
        InstalledPackage package,
        CancellationToken cancellationToken)
    {
        try
        {
            return await InstalledPackages.Uninstall(package, cancellationToken);
        }
        finally
        {
            RefreshContent();
        }
    }

    private static InstallProgress StageOf(InstalledPackage package, InstallStage stage, bool isLoading)
    {
        return new InstallProgress
        {
            Stage = stage,
            PackageName = package.Name,
            Progress = 0,
            IsLoading = isLoading,
        };
    }

    private void RefreshContent()
    {
        Cache.ClearAssetCaches();
        directoryTree.Invalidate();
        routes.InvalidateRoutes();
        ContentChanged?.Invoke();
    }
}
