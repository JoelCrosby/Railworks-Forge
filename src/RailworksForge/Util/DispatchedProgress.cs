using System;

using Avalonia.Threading;

namespace RailworksForge.Util;

// Progress<T> posts to whatever context created it, which is none in tests; this always reports on the dispatcher.
public sealed class DispatchedProgress<T>(IDispatcher dispatcher, Action<T> report) : IProgress<T>
{
    public void Report(T value)
    {
        dispatcher.Post(() => report(value));
    }
}
