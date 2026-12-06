using CommunityToolkit.Mvvm.ComponentModel;

namespace RailworksForge.ViewModels;

public enum ProgressStepState
{
    Pending,
    Active,
    Done,
}

// One stage of a long load, listed so the user can see what is done and what is still to come.
public partial class ProgressStepViewModel(string title) : ObservableObject
{
    public string Title { get; } = title;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPending))]
    [NotifyPropertyChangedFor(nameof(IsActive))]
    [NotifyPropertyChangedFor(nameof(IsDone))]
    public partial ProgressStepState State { get; set; }

    [ObservableProperty]
    public partial string Detail { get; set; } = string.Empty;

    public bool IsPending => State is ProgressStepState.Pending;

    public bool IsActive => State is ProgressStepState.Active;

    public bool IsDone => State is ProgressStepState.Done;
}
