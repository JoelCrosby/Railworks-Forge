using System.Collections.Generic;
using System.Linq;

using RailworksForge.Core.Packaging;
using RailworksForge.Translations;
using RailworksForge.Util;

namespace RailworksForge.ViewModels;

public sealed class PackagePreviewViewModel(PackagePreview preview)
{
    private const int ListedFileLimit = 50;

    public PackagePreview Preview { get; } = preview;

    public string Name => Preview.Name;

    public string AuthorText { get; } = string.Format(Strings.package_author.CurrentValue, preview.Author);

    public bool IsAlreadyInstalled => Preview.IsAlreadyInstalled;

    public bool ReplacesFiles => !IsAlreadyInstalled && Preview.ReplacedFiles.Count > 0;

    public string StatusText { get; } = FormatStatus(preview);

    public IReadOnlyList<string> ListedReplacedFiles { get; } = preview.ReplacedFiles.Take(ListedFileLimit).ToList();

    public bool HasUnlistedReplacedFiles => Preview.ReplacedFiles.Count > ListedFileLimit;

    public string UnlistedReplacedFilesText { get; } = string.Format(
        Strings.package_more_replaced_files.CurrentValue,
        preview.ReplacedFiles.Count - ListedFileLimit);

    private static string FormatStatus(PackagePreview preview)
    {
        if (preview.IsAlreadyInstalled)
        {
            return Strings.package_already_installed_skipped.CurrentValue;
        }

        var newFiles = string.Format(Strings.package_file_count.CurrentValue, preview.FileCount);

        if (preview.ReplacedFiles.Count is 0)
        {
            return string.Format(Strings.package_adds_files.CurrentValue, newFiles);
        }

        var replacedSize = FileSizeText.Format(preview.ReplacedSize);

        return string.Format(
            Strings.package_replaces_files.CurrentValue,
            newFiles,
            preview.ReplacedFiles.Count,
            replacedSize);
    }
}
