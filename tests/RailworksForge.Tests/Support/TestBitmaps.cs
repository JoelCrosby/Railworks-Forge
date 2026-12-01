using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace RailworksForge.Tests.Support;

// Green sits in the same byte in BGRA and RGBA, so it can be checked without knowing which order Skia decodes to.
public static class TestBitmaps
{
    public const uint Green = 0xFF00FF00;
    public const uint Black = 0xFF000000;

    public static WriteableBitmap Create(int width, int height, Func<int, int, uint>? colourAt = null)
    {
        var bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        var pixels = new int[width * height];

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                pixels[y * width + x] = unchecked((int)(colourAt?.Invoke(x, y) ?? Black));
            }
        }

        using var buffer = bitmap.Lock();

        for (var y = 0; y < height; y++)
        {
            Marshal.Copy(pixels, y * width, buffer.Address + y * buffer.RowBytes, width);
        }

        return bitmap;
    }

    public static byte GreenAt(Bitmap bitmap, int x, int y)
    {
        var pixel = new byte[4];
        var handle = GCHandle.Alloc(pixel, GCHandleType.Pinned);

        try
        {
            bitmap.CopyPixels(new PixelRect(x, y, 1, 1), handle.AddrOfPinnedObject(), pixel.Length, pixel.Length);
        }
        finally
        {
            handle.Free();
        }

        return pixel[1];
    }
}
