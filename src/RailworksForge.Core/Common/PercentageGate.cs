namespace RailworksForge.Core.Common;

// Long loops report progress only when the count reaches a new whole percentage, so the UI isn't sent an update per
// item. Held as a local or a field, it allocates nothing.
internal struct PercentageGate(int total)
{
    private int _lastPercentage = -1;

    public bool TryAdvance(int completed, out int percentage)
    {
        percentage = GetPercentage(completed, total);

        if (percentage == _lastPercentage)
        {
            return false;
        }

        _lastPercentage = percentage;

        return true;
    }

    // For loops run in parallel: last is shared between them, and updates may then arrive out of order.
    public static bool TryAdvance(ref int lastPercentage, int completed, int total, out int percentage)
    {
        percentage = GetPercentage(completed, total);

        return Interlocked.Exchange(ref lastPercentage, percentage) != percentage;
    }

    private static int GetPercentage(int completed, int total)
    {
        return (int)(100L * completed / total);
    }
}

internal static class ProgressExtensions
{
    // Once a run is cancelled its updates would only overwrite what the cancelled state shows.
    public static void ReportUnlessCancelled<T>(this IProgress<T> progress, T update, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        progress.Report(update);
    }
}
