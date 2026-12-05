namespace RailworksForge.Core.Packaging;

public interface IPackageInstallService
{
    event Action? ContentChanged;

    Task<List<PackagePreview>> Preview(IReadOnlyList<string> packagePaths, CancellationToken cancellationToken);

    Task Install(IReadOnlyList<string> packagePaths, bool backUpReplacedFiles, IProgress<InstallProgress> progress);

    List<InstalledPackage> GetInstalledPackages();

    Task<UninstallResult> Uninstall(InstalledPackage package, IProgress<InstallProgress> progress, CancellationToken cancellationToken);
}
