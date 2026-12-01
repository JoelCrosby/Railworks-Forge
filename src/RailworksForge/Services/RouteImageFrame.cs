using System;

using Avalonia;

namespace RailworksForge.Services;

// Most routes the game ships use a 2:1 image, so a new one is cropped to that shape. The width cap keeps it sharp in the
// game's route list without writing files many times larger than the ones it replaces.
public static class RouteImageFrame
{
    public const int MaxWidth = 1024;

    public const int SharpWidth = 512;

    public static bool CanFrame(PixelSize source)
    {
        return source.Width >= 2 && source.Height >= 1;
    }

    // The position slides the crop along whichever side of the source is longer than the frame: 0 is the left or top.
    public static PixelRect GetCrop(PixelSize source, double position)
    {
        var width = Math.Min(source.Width, source.Height * 2) / 2 * 2;
        var height = width / 2;
        var clampedPosition = Math.Clamp(position, 0, 1);
        var x = (int)Math.Round((source.Width - width) * clampedPosition);
        var y = (int)Math.Round((source.Height - height) * clampedPosition);

        return new PixelRect(x, y, width, height);
    }

    public static PixelSize GetOutputSize(PixelRect crop)
    {
        var width = Math.Min(MaxWidth, crop.Width);

        return new PixelSize(width, width / 2);
    }
}
