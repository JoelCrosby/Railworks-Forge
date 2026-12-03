using NSubstitute;

using RailworksForge.Services;

namespace RailworksForge.Tests.Services;

public class AppLifetimeServiceTests
{
    [Fact]
    public void Restart_WithADownloadedUpdate_InstallsIt()
    {
        var updates = Substitute.For<IUpdateService>();
        updates.HasDownloadedUpdate.Returns(true);

        new AppLifetimeService(updates).Restart();

        updates.Received(1).InstallAfterExit();
    }
}
