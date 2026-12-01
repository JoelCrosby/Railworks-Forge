using Avalonia;
using Avalonia.Media.Imaging;

namespace RailworksForge.Services;

public interface IRouteImageEncoder
{
    OpenedImage? Open(string path);

    byte[] Encode(Bitmap source, PixelRect crop);
}

// Large photos are opened at a reduced size, so the file's own size is kept to show the user.
public sealed record OpenedImage(Bitmap Bitmap, PixelSize OriginalSize);
