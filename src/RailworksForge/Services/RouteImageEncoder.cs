using System;
using System.IO;

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using Serilog;

using SkiaSharp;

namespace RailworksForge.Services;

public class RouteImageEncoder : IRouteImageEncoder
{
    // About 64 MB of pixels. Far more than a 1024 px route image needs, while a 48 MP photo would otherwise take 190 MB.
    private const double MaxDecodedPixels = 16_000_000;

    public OpenedImage? Open(string path)
    {
        try
        {
            using var codec = SKCodec.Create(path);

            if (codec is null)
            {
                return null;
            }

            var origin = codec.EncodedOrigin;
            var encodedSize = codec.Info.Size;
            var originalSize = SwapsSides(origin)
                ? new PixelSize(encodedSize.Height, encodedSize.Width)
                : new PixelSize(encodedSize.Width, encodedSize.Height);

            if (!RouteImageFrame.CanFrame(originalSize))
            {
                return null;
            }

            using var decoded = Decode(codec);
            using var rotated = Rotate(decoded, origin);
            var oriented = rotated ?? decoded;
            var size = new PixelSize(oriented.Width, oriented.Height);
            var dpi = new Vector(96, 96);
            var bitmap = new Bitmap(PixelFormat.Bgra8888, AlphaFormat.Premul, oriented.GetPixels(), size, dpi, oriented.RowBytes);

            return new OpenedImage(bitmap, originalSize);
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

    // JPEG and WebP decode straight to a smaller size. Skia can't read a PNG part by part, so a large one is decoded in
    // full and shrunk at once, leaving only the reduced copy alive.
    private static SKBitmap Decode(SKCodec codec)
    {
        var fullSize = codec.Info.Size;
        var pixelCount = (double)fullSize.Width * fullSize.Height;
        var scale = Math.Min(1, Math.Sqrt(MaxDecodedPixels / pixelCount));
        var scaledSize = codec.GetScaledDimensions((float)scale);
        var decoded = DecodeAt(codec, scaledSize);
        var scaledPixelCount = (double)scaledSize.Width * scaledSize.Height;
        var isSmallEnough = scaledPixelCount <= MaxDecodedPixels * 1.5;

        if (isSmallEnough)
        {
            return decoded;
        }

        using (decoded)
        {
            var reducedInfo = CreateInfo((int)(fullSize.Width * scale), (int)(fullSize.Height * scale));

            return decoded.Resize(reducedInfo, new SKSamplingOptions(SKCubicResampler.Mitchell));
        }
    }

    private static SKBitmap DecodeAt(SKCodec codec, SKSizeI size)
    {
        var info = CreateInfo(size.Width, size.Height);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());

        if (!IsDecoded(result))
        {
            bitmap.Dispose();

            throw new InvalidDataException($"image decode failed: {result}");
        }

        return bitmap;
    }

    private static SKImageInfo CreateInfo(int width, int height)
    {
        return new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
    }

    private static bool IsDecoded(SKCodecResult result)
    {
        return result is SKCodecResult.Success or SKCodecResult.IncompleteInput;
    }

    private static bool SwapsSides(SKEncodedOrigin origin)
    {
        return origin is SKEncodedOrigin.LeftTop
            or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom
            or SKEncodedOrigin.LeftBottom;
    }

    // Cameras and phones store pixels as the sensor saw them and record the rotation in the EXIF orientation tag.
    private static SKBitmap? Rotate(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft)
        {
            return null;
        }

        var width = bitmap.Width;
        var height = bitmap.Height;
        var orientedInfo = SwapsSides(origin) ? bitmap.Info.WithSize(height, width) : bitmap.Info;
        var oriented = new SKBitmap(orientedInfo);
        var transform = origin switch
        {
            SKEncodedOrigin.TopRight => SKMatrix.CreateScaleTranslation(-1, 1, width, 0),
            SKEncodedOrigin.BottomRight => SKMatrix.CreateScaleTranslation(-1, -1, width, height),
            SKEncodedOrigin.BottomLeft => SKMatrix.CreateScaleTranslation(1, -1, 0, height),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),
            _ => SKMatrix.Identity,
        };

        using var canvas = new SKCanvas(oriented);

        canvas.SetMatrix(transform);
        canvas.DrawBitmap(bitmap, 0, 0);

        return oriented;
    }
}
