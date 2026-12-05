using RailworksForge.Core.Packaging;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public sealed class InstalledPackageViewModel(InstalledPackage package)
{
    public InstalledPackage Package { get; } = package;

    public string Name => Package.Name;

    public string AuthorText { get; } = string.Format(Strings.package_author.CurrentValue, package.Author);

    public string FilesText { get; } = string.Format(Strings.package_file_count.CurrentValue, package.Files.Count);

    public bool HasInstallBackup => Package.HasInstallBackup;

    public string SearchIndex { get; } = $"{package.Name} {package.Author}".ToLowerInvariant();
}
