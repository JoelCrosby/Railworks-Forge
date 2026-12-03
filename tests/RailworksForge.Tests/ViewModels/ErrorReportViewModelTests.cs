using NSubstitute;

using RailworksForge.Core.Config;
using RailworksForge.Core.Diagnostics;
using RailworksForge.Services;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

public class ErrorReportViewModelTests
{
    private readonly IClipboardService _clipboard = Substitute.For<IClipboardService>();
    private readonly ILauncherService _launcher = Substitute.For<ILauncherService>();
    private readonly IAppLifetimeService _lifetime = Substitute.For<IAppLifetimeService>();

    [Fact]
    public async Task ReportProblem_CopiesTheReportAndOpensAShortIssueLink()
    {
        var report = new CrashReport { Summary = new string('x', 5000), Text = new string('y', 50_000) };
        var viewModel = new ErrorReportViewModel(_clipboard, _launcher, _lifetime, new AppDirectories(), report);

        await viewModel.ReportProblemCommand.ExecuteAsync(null);

        await _clipboard.Received(1).SetText(report.Text);
        _launcher.Received(1).OpenUri(Arg.Is<string>(uri => uri.Contains("/issues/new?title=xxx") && uri.Length < 2000));
        Assert.True(viewModel.IsCopied);
    }

    [Fact]
    public async Task ReportProblem_WhenTheClipboardIsHeld_StillOpensTheIssue()
    {
        var report = new CrashReport { Summary = "Broken", Text = "Details" };
        var viewModel = new ErrorReportViewModel(_clipboard, _launcher, _lifetime, new AppDirectories(), report);
        _clipboard.SetText(Arg.Any<string>()).Returns(Task.FromException(new InvalidOperationException("held")));

        await viewModel.ReportProblemCommand.ExecuteAsync(null);

        _launcher.Received(1).OpenUri(Arg.Is<string>(uri => uri.Contains("title=Broken")));
        Assert.False(viewModel.IsCopied);
    }
}
