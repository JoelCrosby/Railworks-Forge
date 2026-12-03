using System;
using System.Threading.Tasks;

using Velopack;
using Velopack.Sources;

namespace RailworksForge.Services;

public class UpdateService : IUpdateService
{
    // Set by build/smoke-test.ps1, whose installed copy would otherwise replace itself with the latest release.
    private const string DisableVariable = "RAILWORKS_FORGE_DISABLE_UPDATES";

    private readonly Lazy<UpdateManager> _manager = new(CreateManager);

    public bool HasDownloadedUpdate => _manager.Value.UpdatePendingRestart is not null;

    public bool IsAnotherCopyRunning => RunningCopies.IsAnotherRunning();

    public async Task<string?> DownloadLatest()
    {
        var manager = _manager.Value;

        var isDisabled = Environment.GetEnvironmentVariable(DisableVariable) is "1";

        // Development builds and the Linux packages weren't installed by Velopack.
        if (isDisabled || !manager.IsInstalled)
        {
            return null;
        }

        var update = await manager.CheckForUpdatesAsync();

        if (update is null)
        {
            return null;
        }

        await manager.DownloadUpdatesAsync(update);

        return update.TargetFullRelease.Version.ToString();
    }

    public void InstallAfterExit()
    {
        _manager.Value.WaitExitThenApplyUpdates(_manager.Value.UpdatePendingRestart);
    }

    private static UpdateManager CreateManager()
    {
        var source = new GithubSource(AppInfo.SourceCodeUri, accessToken: null, prerelease: false);

        return new UpdateManager(source);
    }
}
