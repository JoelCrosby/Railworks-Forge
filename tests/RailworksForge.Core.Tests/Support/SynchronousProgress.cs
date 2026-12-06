namespace RailworksForge.Core.Tests.Support;

// Progress<T> reports on the thread pool, so a test would race its own assertions; this reports as it is told.
internal sealed class SynchronousProgress<T>(Action<T> report) : IProgress<T>
{
    public void Report(T value)
    {
        report(value);
    }
}
