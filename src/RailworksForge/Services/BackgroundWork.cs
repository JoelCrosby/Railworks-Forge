using System;

using RailworksForge.ViewModels;

namespace RailworksForge.Services;

public class BackgroundWork : IBackgroundWork
{
    public event Action? Changed
    {
        add => LoadingOperation.RunningChanged += value;
        remove => LoadingOperation.RunningChanged -= value;
    }

    public bool IsRunning => LoadingOperation.IsAnyRunning;
}
