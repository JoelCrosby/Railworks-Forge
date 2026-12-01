using System;
using System.Linq;
using System.Threading.Tasks;

using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

using RailworksForge.Util;

namespace RailworksForge.Services;

public class ClipboardService : IClipboardService
{
    public Task SetText(string text)
    {
        return GetClipboard().SetTextAsync(text);
    }

    public Task<Bitmap?> GetBitmap()
    {
        return GetClipboard().TryGetBitmapAsync();
    }

    public async Task<string?> GetFilePath()
    {
        var files = await GetClipboard().TryGetFilesAsync();

        return files?.FirstOrDefault()?.TryGetLocalPath();
    }

    private static IClipboard GetClipboard()
    {
        return Utils.GetApplicationWindow().Clipboard ?? throw new Exception("unable to get clipboard instance");
    }
}
