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
    private const string UnreadablePath = "/home/user/Pictures/route-shot.tga";

    private readonly RouteViewModel _route = new(TestData.Route());
    private readonly IRouteService _routes = Substitute.For<IRouteService>();
    private readonly IRouteImageEncoder _encoder = Substitute.For<IRouteImageEncoder>();
    private readonly IStoragePickerService _picker = Substitute.For<IStoragePickerService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();

    [Fact]
    public Task Save_IsUnavailableUntilAnImageLoads()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();

            Assert.False(dialog.SaveCommand.CanExecute(null));
            Assert.True(dialog.ShowsDropZone);

            await OpenPhoto(dialog, 1600, 1000);

            Assert.True(dialog.SaveCommand.CanExecute(null));
            Assert.False(dialog.ShowsDropZone);
            Assert.NotNull(dialog.Preview);
        });
    }

    [Fact]
    public Task Open_UnreadableFile_ShowsAnErrorAndKeepsSaveOff()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();

            await dialog.Open(UnreadablePath);

            Assert.True(dialog.HasError);
            Assert.Contains("route-shot.tga", dialog.ErrorMessage);
            Assert.False(dialog.SaveCommand.CanExecute(null));
        });
    }

    [Fact]
    public Task Open_ClearsAnEarlierError()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            await dialog.Open(UnreadablePath);

            await OpenPhoto(dialog, 1600, 1000);

            Assert.False(dialog.HasError);
        });
    }

    [Fact]
    public Task Open_FlagsACropTooSmallToLookSharp()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();

            await OpenPhoto(dialog, 400, 250);

            Assert.True(dialog.IsLowResolution);
            Assert.Contains("400", dialog.LowResolutionText);
        });
    }

    [Fact]
    public Task Open_LargeImage_IsNotLowResolution()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();

            await OpenPhoto(dialog, 1600, 1000);

            Assert.False(dialog.IsLowResolution);
            Assert.Null(dialog.LowResolutionText);
        });
    }

    [Fact]
    public Task Open_ShowsTheFilesOwnSizeForAPhotoOpenedSmaller()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            var opened = new OpenedImage(TestBitmaps.Create(1600, 1200), new PixelSize(8000, 6000));
            _encoder.Open(PhotoPath).Returns(opened);

            await dialog.Open(PhotoPath);

            Assert.Equal(new PixelSize(8000, 6000), dialog.SourceSize);
            Assert.Contains("8000", dialog.SizesText);
        });
    }

    [Fact]
    public Task Open_DisablesOpeningAndSavingUntilTheImageIsRead()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            var release = new ManualResetEventSlim();
            var bitmap = TestBitmaps.Create(800, 400);
            _encoder.Open(PhotoPath).Returns(_ =>
            {
                release.Wait(TimeSpan.FromSeconds(5));

                return new OpenedImage(bitmap, bitmap.PixelSize);
            });

            var opening = dialog.Open(PhotoPath);

            Assert.True(dialog.IsOpening);
            Assert.False(dialog.ChooseImageCommand.CanExecute(null));
            Assert.False(dialog.PasteImageCommand.CanExecute(null));
            Assert.False(dialog.SaveCommand.CanExecute(null));

            release.Set();
            await opening;

            Assert.False(dialog.IsOpening);
            Assert.True(dialog.ChooseImageCommand.CanExecute(null));
            Assert.True(dialog.SaveCommand.CanExecute(null));
        });
    }

    [Fact]
    public Task Open_AfterTheDialogCloses_ReleasesTheImage()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            var bitmap = TestBitmaps.Create(800, 400);
            var release = new ManualResetEventSlim();
            _encoder.Open(PhotoPath).Returns(_ =>
            {
                release.Wait(TimeSpan.FromSeconds(5));

                return new OpenedImage(bitmap, bitmap.PixelSize);
            });

            var opening = dialog.Open(PhotoPath);
            dialog.Deactivate();
            release.Set();
            await opening;

            Assert.False(dialog.HasSource);
            Assert.ThrowsAny<Exception>(() => TestBitmaps.GreenAt(bitmap, 0, 0));
        });
    }

    [Fact]
    public Task CropPosition_MovesTheCropAlongTheSpareSide()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            await OpenPhoto(dialog, 1600, 1000);

            dialog.CropPosition = 1;

            Assert.Equal(new PixelRect(0, 200, 1600, 800), dialog.Crop);
        });
    }

    [Fact]
    public Task Save_EncodesTheChosenCrop()
    {
        return ComponentSession.Run(async () =>
        {
            byte[] png = [0x89, 0x50, 0x4E, 0x47];
            var dialog = await CreateDialog();
            var source = await OpenPhoto(dialog, 1600, 1000);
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
        return ComponentSession.Run(async () =>
        {
            _routes.HasReplacedImage(_route.Model).Returns(true);
            var dialog = await CreateDialog();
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
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            _picker.PickFile(Arg.Any<string>(), Arg.Any<FileTypeFilter>()).Returns(PhotoPath);
            ReturnPhoto(800, 600);

            await dialog.ChooseImageCommand.ExecuteAsync(null);

            Assert.True(dialog.HasSource);
        });
    }

    [Fact]
    public Task PasteImage_WithoutAnImage_ShowsAnError()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            _clipboard.GetBitmap().Returns((Bitmap?)null);

            await dialog.PasteImageCommand.ExecuteAsync(null);

            Assert.True(dialog.HasError);
            Assert.False(dialog.HasSource);
        });
    }

    [Fact]
    public Task PasteImage_ShowsTheClipboardImage()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            _clipboard.GetBitmap().Returns(TestBitmaps.Create(1200, 600));

            await dialog.PasteImageCommand.ExecuteAsync(null);

            Assert.True(dialog.HasSource);
            Assert.Equal(new PixelRect(0, 0, 1200, 600), dialog.Crop);
            Assert.Equal(new PixelSize(1200, 600), dialog.SourceSize);
        });
    }

    [Fact]
    public Task PasteImage_SameBitmapAgain_KeepsItUsable()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            var bitmap = TestBitmaps.Create(1200, 600, (_, _) => TestBitmaps.Green);
            _clipboard.GetBitmap().Returns(bitmap);

            await dialog.PasteImageCommand.ExecuteAsync(null);
            await dialog.PasteImageCommand.ExecuteAsync(null);

            Assert.Same(bitmap, dialog.Source);
            Assert.True(TestBitmaps.GreenAt(bitmap, 0, 0) > 200);
        });
    }

    [Fact]
    public Task PasteImage_OpensAnImageFileCopiedInAFileManager()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            _clipboard.GetBitmap().Returns((Bitmap?)null);
            _clipboard.GetFilePath().Returns(PhotoPath);
            ReturnPhoto(1200, 600);

            await dialog.PasteImageCommand.ExecuteAsync(null);

            Assert.True(dialog.HasSource);
            Assert.False(dialog.HasError);
        });
    }

    [Fact]
    public Task Open_ReleasesTheImageItReplaces()
    {
        return ComponentSession.Run(async () =>
        {
            var dialog = await CreateDialog();
            var first = await OpenPhoto(dialog, 1600, 1000);

            await OpenPhoto(dialog, 800, 600);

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

    private async Task<ChangeRouteImageViewModel> CreateDialog()
    {
        var dialog = new ChangeRouteImageViewModel(_route, _routes, _encoder, _picker, _clipboard);

        await dialog.Activate();

        return dialog;
    }

    private Bitmap ReturnPhoto(int width, int height)
    {
        var bitmap = TestBitmaps.Create(width, height);
        _encoder.Open(PhotoPath).Returns(new OpenedImage(bitmap, bitmap.PixelSize));

        return bitmap;
    }

    private async Task<Bitmap> OpenPhoto(ChangeRouteImageViewModel dialog, int width, int height)
    {
        var bitmap = ReturnPhoto(width, height);

        await dialog.Open(PhotoPath);

        return bitmap;
    }
}
