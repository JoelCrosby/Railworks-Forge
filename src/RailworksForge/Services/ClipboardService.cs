using System;
using System.Threading.Tasks;

using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;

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

    private static IClipboard GetClipboard()
    {
        return Utils.GetApplicationWindow().Clipboard ?? throw new Exception("unable to get clipboard instance");
    }
}
