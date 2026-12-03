using NSubstitute;
using NSubstitute.ExceptionExtensions;

using RailworksForge.Core.Scenarios;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class UpdateViewModelTests
{
    private readonly IUpdateService _updates = Substitute.For<IUpdateService>();
    private readonly IAppLifetimeService _lifetime = Substitute.For<IAppLifetimeService>();
    private readonly INavigationService _navigation = Substitute.For<INavigationService>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly IBackgroundWork _work = Substitute.For<IBackgroundWork>();
    private readonly UpdateViewModel _update;

    public UpdateViewModelTests()
    {
        _navigation.CurrentEditor.Returns((IScenarioEditor?)null);
        _update = new UpdateViewModel(_updates, _lifetime, _navigation, _work, _dialogs);
    }

    [Fact]
    public async Task Check_WithADownloadedUpdate_ShowsItUntilDismissed()
    {
        _updates.DownloadLatest().Returns("1.2.0");

        await _update.Check();

        Assert.True(_update.IsReady);
        Assert.Equal("1.2.0", _update.Version);

        _update.DismissCommand.Execute(null);

        Assert.False(_update.IsReady);
        _updates.DidNotReceive().InstallAfterExit();
    }

    [Fact]
    public async Task Check_WithoutAnUpdate_ShowsNothing()
    {
        _updates.DownloadLatest().Returns((string?)null);

        await _update.Check();

        Assert.False(_update.IsReady);
    }

    [Fact]
    public async Task Check_WhenOffline_ShowsNothing()
    {
        _updates.DownloadLatest().ThrowsAsync(new HttpRequestException("offline"));

        await _update.Check();

        Assert.False(_update.IsReady);
    }

    [Fact]
    public async Task Restart_InstallsTheUpdateAfterShuttingDown()
    {
        await _update.RestartCommand.ExecuteAsync(null);

        Received.InOrder(() =>
        {
            _updates.InstallAfterExit();
            _lifetime.Shutdown();
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Restart_WithUnsavedChanges_OnlyContinuesWhenTheyAreDiscarded(bool discard)
    {
        var editor = Substitute.For<IScenarioEditor>();
        editor.HasPendingChanges.Returns(true);
        _navigation.CurrentEditor.Returns(editor);
        _dialogs.Show(Arg.Any<DialogViewModel<bool>>()).Returns(discard);

        await _update.RestartCommand.ExecuteAsync(null);

        var expectedCalls = discard ? 1 : 0;

        _updates.Received(expectedCalls).InstallAfterExit();
        _lifetime.Received(expectedCalls).Shutdown();
    }

    [Fact]
    public async Task Restart_WithAnotherCopyRunning_AsksToCloseItFirst()
    {
        _updates.IsAnotherCopyRunning.Returns(true);

        await _update.RestartCommand.ExecuteAsync(null);

        Assert.True(_update.IsBlockedByAnotherCopy);
        _updates.DidNotReceive().InstallAfterExit();
        _lifetime.DidNotReceive().Shutdown();

        _updates.IsAnotherCopyRunning.Returns(false);

        await _update.RestartCommand.ExecuteAsync(null);

        Assert.False(_update.IsBlockedByAnotherCopy);
        _lifetime.Received(1).Shutdown();
    }

    [Fact]
    public void Restart_IsUnavailableWhileWorkIsRunning()
    {
        var notifications = 0;
        _update.RestartCommand.CanExecuteChanged += (_, _) => notifications++;

        _work.IsRunning.Returns(true);
        _work.Changed += Raise.Event<Action>();

        Assert.Equal(1, notifications);
        Assert.False(_update.RestartCommand.CanExecute(null));

        _work.IsRunning.Returns(false);

        Assert.True(_update.RestartCommand.CanExecute(null));
    }
}
