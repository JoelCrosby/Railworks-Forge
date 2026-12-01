using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using SkiaSharp;

namespace RailworksForge.Tests.Support;

// Green sits in the same byte in BGRA and RGBA, so it can be checked without knowing which order Skia decodes to.
public static class TestBitmaps
{
    public const uint Green = 0xFF00FF00;
    public const uint Black = 0xFF000000;

    public static WriteableBitmap Create(int width, int height, Func<int, int, uint>? colourAt = null, double dpi = 96)
    {
        var bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(dpi, dpi), PixelFormat.Bgra8888, AlphaFormat.Premul);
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

    public static byte[] SolidJpeg(int width, int height, uint colour)
    {
        using var bitmap = new SKBitmap(width, height);

        bitmap.Erase(new SKColor(colour));

        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);

        return data.ToArray();
    }

    public static byte[] SolidPng(int width, int height, uint colour, int blackFromRow)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(new SKColor(colour));
            canvas.DrawRect(0, blackFromRow, width, height - blackFromRow, new SKPaint { Color = SKColors.Black });
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 1);

        return data.ToArray();
    }

    // SkiaSharp writes no EXIF, so the orientation segment is added by hand straight after the JPEG's start marker.
    public static byte[] Jpeg(int width, int height, Func<int, int, uint> colourAt, byte? exifOrientation = null)
    {
        using var bitmap = new SKBitmap(width, height);

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                bitmap.SetPixel(x, y, new SKColor(colourAt(x, y)));
            }
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 95);
        var jpeg = data.ToArray();

        if (exifOrientation is not { } orientation)
        {
            return jpeg;
        }

        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22,
            (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0x00, 0x00,
            (byte)'M', (byte)'M', 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08,
            0x00, 0x01,
            0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x00, orientation, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
        ];

        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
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
