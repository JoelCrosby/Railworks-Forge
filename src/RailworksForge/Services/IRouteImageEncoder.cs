using Avalonia;
using Avalonia.Media.Imaging;

namespace RailworksForge.Services;

public interface IRouteImageEncoder
{
    Bitmap? Open(string path);

    byte[] Encode(Bitmap source, PixelRect crop);
}
