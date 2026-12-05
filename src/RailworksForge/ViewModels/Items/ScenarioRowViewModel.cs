using Avalonia.Media.Imaging;

using CommunityToolkit.Mvvm.ComponentModel;

using RailworksForge.Core.Content;
using RailworksForge.Core.Scenarios;

namespace RailworksForge.ViewModels;

public partial class ScenarioRowViewModel(Scenario scenario, ContentOrigin? origin = null) : ObservableObject
{
    public Scenario Scenario { get; } = scenario;

    public ContentOrigin Origin { get; } = origin ?? ContentOrigin.None;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Result))]
    [NotifyPropertyChangedFor(nameof(IsCompleted))]
    [NotifyPropertyChangedFor(nameof(IsFailed))]
    [NotifyPropertyChangedFor(nameof(HasScore))]
    [NotifyPropertyChangedFor(nameof(Medal))]
    public partial ScenarioPlayerInfo PlayerInfo { get; set; } = scenario.PlayerInfo;

    public ScenarioResult Result => PlayerInfo.Completion switch
    {
        "CompletedSuccessfully" => ScenarioResult.Completed,
        "CompletedFailed" or "CompletedFailedConsist" => ScenarioResult.Failed,
        _ => ScenarioResult.None,
    };

    public bool IsCompleted => Result is ScenarioResult.Completed;

    public bool IsFailed => Result is ScenarioResult.Failed;

    public bool HasScore => PlayerInfo.Score > 0;

    public ScenarioMedal Medal => PlayerInfo.MedalsAwarded switch
    {
        1 => ScenarioMedal.Bronze,
        2 => ScenarioMedal.Silver,
        3 => ScenarioMedal.Gold,
        _ => ScenarioMedal.None,
    };

    [ObservableProperty]
    public partial Bitmap? LocomotiveImage { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMissingContent))]
    [NotifyPropertyChangedFor(nameof(HasContentError))]
    public partial ScenarioContentStatus? ContentStatus { get; set; }

    public bool HasMissingContent => ContentStatus is { HasMissingContent: true };

    public bool HasContentError => ContentStatus is { Error: not null };

    public void RefreshPlayerInfo()
    {
        PlayerInfo = Scenario.PlayerInfo;
    }
}
