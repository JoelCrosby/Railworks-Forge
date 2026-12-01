using System;
using System.IO;

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

using Serilog;

namespace RailworksForge.Services;

public class RouteImageEncoder : IRouteImageEncoder
{
    public Bitmap? Open(string path)
    {
        try
        {
            var bitmap = new Bitmap(path);

            if (RouteImageFrame.CanFrame(bitmap.PixelSize))
            {
                return bitmap;
            }

            bitmap.Dispose();

            return null;
        }
        catch (Exception e)
        {
            Log.Debug(e, "could not read {Path} as an image", path);

            return null;
        }
    }

    public byte[] Encode(Bitmap source, PixelRect crop)
    {
        var outputSize = RouteImageFrame.GetOutputSize(crop);
        var outputBounds = new Rect(0, 0, outputSize.Width, outputSize.Height);

        using var target = new RenderTargetBitmap(outputSize);

        using (var context = target.CreateDrawingContext())
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
        {
            context.DrawImage(source, crop.ToRect(1), outputBounds);
        }

        using var stream = new MemoryStream();

        target.Save(stream, PngBitmapEncoderOptions.Default);

        return stream.ToArray();
    }
}
