using Avalonia;
using Avalonia.Media.Imaging;

using NSubstitute;

using RailworksForge.Core.Content;
using RailworksForge.Core.Routes;
using RailworksForge.Services;
using RailworksForge.Tests.Components;
using RailworksForge.Tests.Support;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(ComponentSession.CollectionName)]
public class ChangeRouteImageViewModelTests
{
    private const string PhotoPath = "/home/user/Pictures/highland-line.jpg";

    private readonly RouteViewModel _route = new(TestData.Route());
    private readonly IRouteService _routes = Substitute.For<IRouteService>();
    private readonly IRouteImageEncoder _encoder = Substitute.For<IRouteImageEncoder>();
    private readonly IStoragePickerService _picker = Substitute.For<IStoragePickerService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();

    [Fact]
    public Task Save_IsUnavailableUntilAnImageLoads()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();

            Assert.False(dialog.SaveCommand.CanExecute(null));
            Assert.True(dialog.ShowsDropZone);

            OpenPhoto(dialog, 1600, 1000);

            Assert.True(dialog.SaveCommand.CanExecute(null));
            Assert.False(dialog.ShowsDropZone);
            Assert.NotNull(dialog.Preview);
        });
    }

    [Fact]
    public Task Open_UnreadableFile_ShowsAnErrorAndKeepsSaveOff()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();

            dialog.Open("/home/user/Pictures/route-shot.tga");

            Assert.True(dialog.HasError);
            Assert.Contains("route-shot.tga", dialog.ErrorMessage);
            Assert.False(dialog.SaveCommand.CanExecute(null));
        });
    }

    [Fact]
    public Task Open_ClearsAnEarlierError()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();
            dialog.Open("/home/user/Pictures/route-shot.tga");

            OpenPhoto(dialog, 1600, 1000);

            Assert.False(dialog.HasError);
        });
    }

    [Fact]
    public Task Open_FlagsACropTooSmallToLookSharp()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();

            OpenPhoto(dialog, 400, 250);

            Assert.True(dialog.IsLowResolution);
            Assert.Contains("400", dialog.LowResolutionText);
        });
    }

    [Fact]
    public Task Open_LargeImage_IsNotLowResolution()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();

            OpenPhoto(dialog, 1600, 1000);

            Assert.False(dialog.IsLowResolution);
            Assert.Null(dialog.LowResolutionText);
        });
    }

    [Fact]
    public Task CropPosition_MovesTheCropAlongTheSpareSide()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();
            OpenPhoto(dialog, 1600, 1000);

            dialog.CropPosition = 1;

            Assert.Equal(new PixelRect(0, 200, 1600, 800), dialog.Crop);
        });
    }

    [Fact]
    public Task Save_EncodesTheChosenCrop()
    {
        return ComponentSession.Run(() =>
        {
            byte[] png = [0x89, 0x50, 0x4E, 0x47];
            var dialog = CreateDialog();
            var source = OpenPhoto(dialog, 1600, 1000);
            dialog.CropPosition = 0;
            _encoder.Encode(source, new PixelRect(0, 0, 1600, 800)).Returns(png);
            object? result = null;
            dialog.CloseRequested += closed => result = closed;

            dialog.SaveCommand.Execute(null);

            var change = Assert.IsType<RouteImageChange>(result);
            Assert.Same(png, change.Image);
        });
    }

    [Fact]
    public Task RestoreOriginal_ClosesWithARestoreRequest()
    {
        return ComponentSession.Run(() =>
        {
            _routes.HasReplacedImage(_route.Model).Returns(true);
            var dialog = CreateDialog();
            object? result = null;
            dialog.CloseRequested += closed => result = closed;

            dialog.RestoreOriginalCommand.Execute(null);

            Assert.True(dialog.HasReplacedImage);
            Assert.Same(RouteImageChange.RestoreOriginal, result);
        });
    }

    [Fact]
    public Task ChooseImage_OpensThePickedFile()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();
            _picker.PickFile(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns(PhotoPath);
            _encoder.Open(PhotoPath).Returns(TestBitmaps.Create(800, 600));

            dialog.ChooseImageCommand.Execute(null);

            Assert.True(dialog.HasSource);
        });
    }

    [Fact]
    public Task PasteImage_WithoutAnImage_ShowsAnError()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();
            _clipboard.GetBitmap().Returns((Bitmap?)null);

            dialog.PasteImageCommand.Execute(null);

            Assert.True(dialog.HasError);
            Assert.False(dialog.HasSource);
        });
    }

    [Fact]
    public Task PasteImage_ShowsTheClipboardImage()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();
            _clipboard.GetBitmap().Returns(TestBitmaps.Create(1200, 600));

            dialog.PasteImageCommand.Execute(null);

            Assert.True(dialog.HasSource);
            Assert.Equal(new PixelRect(0, 0, 1200, 600), dialog.Crop);
        });
    }

    [Fact]
    public Task PasteImage_OpensAnImageFileCopiedInAFileManager()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();
            _clipboard.GetBitmap().Returns((Bitmap?)null);
            _clipboard.GetFilePath().Returns(PhotoPath);
            _encoder.Open(PhotoPath).Returns(TestBitmaps.Create(1200, 600));

            dialog.PasteImageCommand.Execute(null);

            Assert.True(dialog.HasSource);
            Assert.False(dialog.HasError);
        });
    }

    [Fact]
    public Task Open_ReleasesTheImageItReplaces()
    {
        return ComponentSession.Run(() =>
        {
            var dialog = CreateDialog();
            var first = OpenPhoto(dialog, 1600, 1000);

            OpenPhoto(dialog, 800, 600);

            Assert.ThrowsAny<Exception>(() => TestBitmaps.GreenAt(first, 0, 0));
        });
    }

    [Fact]
    public Task Notices_FollowTheRoutesOrigin()
    {
        return ComponentSession.Run(() =>
        {
            var dlcRoute = new RouteViewModel(TestData.Route(), ContentOrigin.FromDlc(new SteamAddOn(65255, null)));

            var dialog = new ChangeRouteImageViewModel(dlcRoute, _routes, _encoder, _picker, _clipboard);

            Assert.True(dialog.IsDlc);
            Assert.False(dialog.IsWorkshopItem);
        });
    }

    private ChangeRouteImageViewModel CreateDialog()
    {
        return new ChangeRouteImageViewModel(_route, _routes, _encoder, _picker, _clipboard);
    }

    private Bitmap OpenPhoto(ChangeRouteImageViewModel dialog, int width, int height)
    {
        var bitmap = TestBitmaps.Create(width, height);
        _encoder.Open(PhotoPath).Returns(bitmap);

        dialog.Open(PhotoPath);

        return bitmap;
    }
}
