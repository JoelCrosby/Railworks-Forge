using System.Threading.Tasks;

using Avalonia.Media.Imaging;

namespace RailworksForge.Services;

public interface IClipboardService
{
    Task SetText(string text);

    Task<Bitmap?> GetBitmap();

    Task<string?> GetFilePath();
}
