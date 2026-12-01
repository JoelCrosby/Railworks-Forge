using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Avalonia.Platform.Storage;

using RailworksForge.Util;

namespace RailworksForge.Services;

public class StoragePickerService : IStoragePickerService
{
    public async Task<string?> PickFile(string title, FileTypeFilter fileType)
    {
        var files = await PickFiles(title, fileType, false);

        return files.FirstOrDefault();
    }

    public Task<List<string>> PickFiles(string title, FileTypeFilter fileType)
    {
        return PickFiles(title, fileType, true);
    }

    public async Task<string?> PickFolder(string title)
    {
        var provider = Utils.GetTopWindow().StorageProvider;

        var folders = await provider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
        });

        return folders.FirstOrDefault()?.Path.LocalPath;
    }

    public async Task<string?> SaveTextFile(TextFileSave file)
    {
        var provider = Utils.GetTopWindow().StorageProvider;

        var picked = await provider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = file.Title,
            SuggestedFileName = file.SuggestedFileName,
            FileTypeChoices = [ToPickerFileType(file.FileType)],
            ShowOverwritePrompt = true,
        });

        if (picked is null)
        {
            return null;
        }

        var encoding = new UTF8Encoding(file.IncludeByteOrderMark);

        await using var stream = await picked.OpenWriteAsync();
        await using var writer = new StreamWriter(stream, encoding);

        await writer.WriteAsync(file.Contents);

        return picked.TryGetLocalPath() ?? picked.Name;
    }

    private static async Task<List<string>> PickFiles(string title, FileTypeFilter fileType, bool allowMultiple)
    {
        var provider = Utils.GetTopWindow().StorageProvider;

        var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = allowMultiple,
            FileTypeFilter = [ToPickerFileType(fileType)],
        });

        return files.Select(file => file.Path.LocalPath).ToList();
    }

    private static FilePickerFileType ToPickerFileType(FileTypeFilter fileType)
    {
        return new FilePickerFileType(fileType.Name)
        {
            Patterns = fileType.Patterns,
        };
    }
}
