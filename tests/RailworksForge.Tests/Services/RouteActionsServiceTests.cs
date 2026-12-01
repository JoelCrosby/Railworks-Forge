using NSubstitute;

using RailworksForge.Core.Common;
using RailworksForge.Core.Routes;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.Services;

public class RouteActionsServiceTests
{
    private readonly RouteViewModel _route = new(TestData.Route());
    private readonly IRouteService _routes = Substitute.For<IRouteService>();
    private readonly ITrackService _tracks = Substitute.For<ITrackService>();
    private readonly IImageService _images = Substitute.For<IImageService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly ILauncherService _launcher = Substitute.For<ILauncherService>();
    private readonly LoadingOperation _loading = new();
    private readonly RouteActionsService _service;

    public RouteActionsServiceTests()
    {
        _service = new RouteActionsService(_routes, _tracks, _images, _dialogs);
    }

    [Fact]
    public async Task ReplaceTrack_ReplacesTheChosenTracks()
    {
        var request = new ReplaceTracksRequest { Replacements = [] };
        var dialog = new ReplaceTrackViewModel(_route.Model, _tracks);
        _dialogs.Create<ReplaceTrackViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns(request);

        await _service.ReplaceTrack(_route, _loading);

        await _tracks.Received(1).ReplaceTracks(_route.Model, request);
    }

    [Fact]
    public async Task ReplaceTrack_CancelledDialog_ReplacesNothing()
    {
        var dialog = new ReplaceTrackViewModel(_route.Model, _tracks);
        _dialogs.Create<ReplaceTrackViewModel>(Arg.Any<object[]>()).Returns(dialog);
        _dialogs.Show(dialog).Returns((ReplaceTracksRequest?)null);

        await _service.ReplaceTrack(_route, _loading);

        await _tracks.DidNotReceiveWithAnyArgs().ReplaceTracks(default!, default!);
    }

    [Fact]
    public async Task EditDetails_SavesTheEditedDetailsAndRenamesTheRoute()
    {
        var details = new RouteDetails { Name = LocalisedText.From((GameLanguage.English, "West Coast Main Line")) };
        var edited = details with { Name = LocalisedText.From((GameLanguage.English, "WCML South")) };
        var renamed = _route.Model with { Name = "WCML South" };
        _routes.GetDetails(_route.Model).Returns(details);
        _dialogs.Show(Arg.Any<EditRouteDetailsViewModel>()).Returns(edited);
        _routes.UpdateDetails(_route.Model, edited).Returns(renamed);

        var saved = await _service.EditDetails(_route, _loading);

        Assert.True(saved);
        await _routes.Received(1).UpdateDetails(Arg.Any<Route>(), edited);
        Assert.Equal("WCML South", _route.Name);
        Assert.Equal("wcml south", _route.SearchIndex);
    }

    [Fact]
    public async Task EditDetails_CancelledDialog_SavesNothing()
    {
        var details = new RouteDetails { Name = LocalisedText.From((GameLanguage.English, "West Coast Main Line")) };
        _routes.GetDetails(_route.Model).Returns(details);
        _dialogs.Show(Arg.Any<EditRouteDetailsViewModel>()).Returns((RouteDetails?)null);

        var saved = await _service.EditDetails(_route, _loading);

        Assert.False(saved);
        await _routes.DidNotReceiveWithAnyArgs().UpdateDetails(default!, default!);
    }

    [Fact]
    public async Task EditDetails_ShowsAFailedLoadWithoutOpeningTheDialog()
    {
        _routes.GetDetails(_route.Model).Returns(Task.FromException<RouteDetails>(new IOException("archive is locked")));

        await _service.EditDetails(_route, _loading);

        Assert.Equal("archive is locked", _loading.ErrorMessage);
        await _dialogs.DidNotReceiveWithAnyArgs().Show(Arg.Any<EditRouteDetailsViewModel>());
    }

    [Fact]
    public async Task ChangeImage_SavesTheNewImageAndRereadsTheThumbnail()
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47];
        var change = new RouteImageChange { Image = png };
        ShowImageDialogReturning(change);

        await _service.ChangeImage(_route, _loading);

        await _routes.Received(1).UpdateImage(_route.Model, png, Arg.Any<CancellationToken>());
        _images.Received(1).InvalidateRouteImage(_route.Model);
        _images.Received(1).GetRouteImage(_route.Model);
    }

    [Fact]
    public async Task ChangeImage_RestoresTheOriginalImage()
    {
        ShowImageDialogReturning(RouteImageChange.RestoreOriginal);

        await _service.ChangeImage(_route, _loading);

        await _routes.Received(1).RestoreOriginalImage(_route.Model, Arg.Any<CancellationToken>());
        await _routes.DidNotReceiveWithAnyArgs().UpdateImage(default!, default!, default);
    }

    [Fact]
    public async Task ChangeImage_CancelledDialog_ChangesNothing()
    {
        ShowImageDialogReturning(null);

        await _service.ChangeImage(_route, _loading);

        await _routes.DidNotReceiveWithAnyArgs().UpdateImage(default!, default!, default);
        await _routes.DidNotReceiveWithAnyArgs().RestoreOriginalImage(default!, default);
    }

    private void ShowImageDialogReturning(RouteImageChange? change)
    {
        var dialog = new ChangeRouteImageViewModel(
            _route,
            _routes,
            Substitute.For<IRouteImageEncoder>(),
            Substitute.For<IStoragePickerService>(),
            _clipboard);
        _dialogs.Create<ChangeRouteImageViewModel>(_route).Returns(dialog);
        _dialogs.Show(dialog).Returns(change);
    }

    [Fact]
    public async Task CheckAssets_OpensTheAssetCheckForThisRoute()
    {
        var dialog = new CheckAssetsViewModel(
            _route.Model,
            Substitute.For<IRouteAssetCheckService>(),
            _clipboard,
            _launcher,
            _dialogs);
        _dialogs.Create<CheckAssetsViewModel>(_route.Model).Returns(dialog);

        await _service.CheckAssets(_route);

        await _dialogs.Received(1).Show(dialog);
    }
}
