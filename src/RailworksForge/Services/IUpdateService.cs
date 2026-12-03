using System.Threading.Tasks;

namespace RailworksForge.Services;

public interface IUpdateService
{
    bool HasDownloadedUpdate { get; }

    // Installing an update closes every running copy, which would lose unsaved edits in the others.
    bool IsAnotherCopyRunning { get; }

    // The downloaded version, or null when there is nothing newer or this copy can't update itself.
    Task<string?> DownloadLatest();

    void InstallAfterExit();
}
