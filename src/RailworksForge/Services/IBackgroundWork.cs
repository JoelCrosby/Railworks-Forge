using System;

namespace RailworksForge.Services;

public interface IBackgroundWork
{
    event Action? Changed;

    bool IsRunning { get; }
}
