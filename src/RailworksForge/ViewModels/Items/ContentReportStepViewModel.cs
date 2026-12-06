using CommunityToolkit.Mvvm.ComponentModel;

using RailworksForge.Core.ContentReports;

namespace RailworksForge.ViewModels;

public enum ContentReportStepState
{
    Pending,
    Active,
    Done,
}

public partial class ContentReportStepViewModel(ContentReportStage stage, string title) : ObservableObject
{
    public ContentReportStage Stage { get; } = stage;

    public string Title { get; } = title;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPending))]
    [NotifyPropertyChangedFor(nameof(IsActive))]
    [NotifyPropertyChangedFor(nameof(IsDone))]
    public partial ContentReportStepState State { get; set; }

    [ObservableProperty]
    public partial string Detail { get; set; } = string.Empty;

    public bool IsPending => State is ContentReportStepState.Pending;

    public bool IsActive => State is ContentReportStepState.Active;

    public bool IsDone => State is ContentReportStepState.Done;
}
