using Avalonia;
using Avalonia.Media.Imaging;

using RailworksForge.Services;
using RailworksForge.Tests.Components;
using RailworksForge.Tests.Support;

namespace RailworksForge.Tests.Services;

public class RouteImageFrameTests
{
    [Theory]
    [InlineData(1600, 1000, 0.0, 0, 0, 1600, 800)]
    [InlineData(1600, 1000, 1.0, 0, 200, 1600, 800)]
    [InlineData(1920, 600, 0.5, 360, 0, 1200, 600)]
    [InlineData(256, 128, 0.5, 0, 0, 256, 128)]
    [InlineData(1001, 1000, 0.5, 0, 250, 1000, 500)]
    public void GetCrop_FitsTheLargest2To1FrameAndSlidesAlongTheSpareSide(
        int sourceWidth,
        int sourceHeight,
        double position,
        int x,
        int y,
        int width,
        int height)
    {
        var crop = RouteImageFrame.GetCrop(new PixelSize(sourceWidth, sourceHeight), position);

        Assert.Equal(new PixelRect(x, y, width, height), crop);
    }

    [Fact]
    public void GetCrop_ClampsPositionsOutsideTheSource()
    {
        var source = new PixelSize(400, 400);

        Assert.Equal(new PixelRect(0, 0, 400, 200), RouteImageFrame.GetCrop(source, -3));
        Assert.Equal(new PixelRect(0, 200, 400, 200), RouteImageFrame.GetCrop(source, 7));
    }

    [Theory]
    [InlineData(1600, 1024)]
    [InlineData(1024, 1024)]
    [InlineData(400, 400)]
    public void GetOutputSize_CapsTheWidthWithoutUpscaling(int cropWidth, int expectedWidth)
    {
        var output = RouteImageFrame.GetOutputSize(new PixelRect(0, 0, cropWidth, cropWidth / 2));

        Assert.Equal(new PixelSize(expectedWidth, expectedWidth / 2), output);
    }

    [Fact]
    public void CanFrame_RejectsImagesTooSmallToCrop()
    {
        Assert.False(RouteImageFrame.CanFrame(new PixelSize(1, 1)));
        Assert.True(RouteImageFrame.CanFrame(new PixelSize(2, 1)));
    }
}

[Collection(ComponentSession.CollectionName)]
public class RouteImageEncoderTests
{
    private readonly RouteImageEncoder _encoder = new();

    [Fact]
    public Task Encode_WritesACappedPngOfTheCroppedArea()
    {
        return ComponentSession.Run(() =>
        {
            using var source = TestBitmaps.Create(2000, 2000, (_, y) => y < 1000 ? TestBitmaps.Green : TestBitmaps.Black);
            var topHalf = RouteImageFrame.GetCrop(source.PixelSize, 0);

            var png = _encoder.Encode(source, topHalf);

            using var written = new Bitmap(new MemoryStream(png));

            Assert.Equal(new PixelSize(1024, 512), written.PixelSize);
            Assert.True(TestBitmaps.GreenAt(written, 0, 0) > 200);
            Assert.True(TestBitmaps.GreenAt(written, 1023, 511) > 200);
        });
    }

    [Fact]
    public Task Encode_ReadsTheCropInPixelsWhateverTheBitmapsDpi()
    {
        return ComponentSession.Run(() =>
        {
            using var source = TestBitmaps.Create(200, 100, (x, _) => x >= 100 ? TestBitmaps.Green : TestBitmaps.Black, dpi: 192);

            var png = _encoder.Encode(source, new PixelRect(100, 0, 100, 50));

            using var written = new Bitmap(new MemoryStream(png));

            Assert.True(TestBitmaps.GreenAt(written, 0, 0) > 200);
            Assert.True(TestBitmaps.GreenAt(written, 99, 49) > 200);
        });
    }

    [Fact]
    public Task Encode_KeepsASmallCropAtItsOwnSize()
    {
        return ComponentSession.Run(() =>
        {
            using var source = TestBitmaps.Create(400, 250);
            var crop = RouteImageFrame.GetCrop(source.PixelSize, 0.5);

            var png = _encoder.Encode(source, crop);

            using var written = new Bitmap(new MemoryStream(png));

            Assert.Equal(new PixelSize(400, 200), written.PixelSize);
        });
    }

    [Theory]
    [InlineData(6)]
    [InlineData(8)]
    public Task Open_TurnsAPhotoUprightFromItsExifOrientation(byte orientation)
    {
        var greenOnLeft = TestBitmaps.Jpeg(80, 40, (x, _) => x < 40 ? TestBitmaps.Green : TestBitmaps.Black, orientation);

        return WithFile(greenOnLeft, path => ComponentSession.Run(() =>
        {
            var opened = _encoder.Open(path)!;
            using var bitmap = opened.Bitmap;

            var greenAtTop = TestBitmaps.GreenAt(bitmap, 20, 10) > 200;
            var greenAtBottom = TestBitmaps.GreenAt(bitmap, 20, 70) > 200;

            Assert.Equal(new PixelSize(40, 80), bitmap.PixelSize);
            Assert.Equal(new PixelSize(40, 80), opened.OriginalSize);
            Assert.Equal(orientation is 6, greenAtTop);
            Assert.Equal(orientation is 8, greenAtBottom);
        }));
    }

    [Fact]
    public Task Open_DecodesALargePhotoAtAReducedSize()
    {
        var photo = TestBitmaps.SolidJpeg(6000, 4000, TestBitmaps.Green);

        return WithFile(photo, path => ComponentSession.Run(() =>
        {
            var opened = _encoder.Open(path)!;
            using var bitmap = opened.Bitmap;
            var size = bitmap.PixelSize;

            Assert.Equal(new PixelSize(6000, 4000), opened.OriginalSize);
            Assert.True(size.Width < 6000);
            Assert.True(size.Width * (double)size.Height <= 24_000_000);
            Assert.Equal(1.5, size.Width / (double)size.Height, 2);
            Assert.True(TestBitmaps.GreenAt(bitmap, size.Width - 1, size.Height - 1) > 200);
        }));
    }

    [Fact]
    public Task Open_ShrinksALargePng()
    {
        var greenTop = TestBitmaps.SolidPng(6000, 4600, TestBitmaps.Green, blackFromRow: 2300);

        return WithFile(greenTop, path => ComponentSession.Run(() =>
        {
            var opened = _encoder.Open(path)!;
            using var bitmap = opened.Bitmap;

            Assert.Equal(new PixelSize(6000, 4600), opened.OriginalSize);
            Assert.True(bitmap.PixelSize.Width * (double)bitmap.PixelSize.Height <= 16_000_000);
            Assert.True(TestBitmaps.GreenAt(bitmap, 100, 10) > 200);
            Assert.True(TestBitmaps.GreenAt(bitmap, 100, bitmap.PixelSize.Height - 10) < 50);
        }));
    }

    [Fact]
    public Task Open_ReturnsNullForAFileThatIsNotAnImage()
    {
        return ComponentSession.Run(() =>
        {
            var path = Path.Join(Path.GetTempPath(), $"not-an-image-{Guid.NewGuid()}.png");
            File.WriteAllText(path, "route notes");

            try
            {
                Assert.Null(_encoder.Open(path));
            }
            finally
            {
                File.Delete(path);
            }
        });
    }

    private static async Task WithFile(byte[] content, Func<string, Task> test)
    {
        var path = Path.Join(Path.GetTempPath(), $"route-image-{Guid.NewGuid()}.jpg");
        await File.WriteAllBytesAsync(path, content);

        try
        {
            await test(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
