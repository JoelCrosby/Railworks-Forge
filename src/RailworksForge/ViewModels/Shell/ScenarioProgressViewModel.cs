using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

using Avalonia.Threading;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Echoes;

using RailworksForge.Core.Scenarios;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public partial class ScenarioProgressViewModel : ObservableObject
{
    private readonly IScenarioDatabaseService _scenarioDatabase;
    private readonly IDispatcher _dispatcher;

    public ScenarioProgressViewModel(IScenarioDatabaseService scenarioDatabase, IDispatcher dispatcher)
    {
        _scenarioDatabase = scenarioDatabase;
        _dispatcher = dispatcher;

        Status = scenarioDatabase.Status;

        scenarioDatabase.StatusChanged += OnStatusChanged;
        TranslationProvider.OnCultureChanged += OnCultureChanged;
    }

    public TimeSpan UpdatedDisplayTime { get; init; } = TimeSpan.FromSeconds(6);

    [ObservableProperty]
    public partial ScenarioProgressStatus Status { get; set; }

    [ObservableProperty]
    public partial bool IsDismissed { get; set; }

    [ObservableProperty]
    public partial bool IsJustUpdated { get; set; }

    public bool IsLoading => Status.State is ScenarioProgressState.Loading;

    public bool HasProgress => Status.HasProgress;

    public bool IsEmpty => Status.State is ScenarioProgressState.NoDatabase;

    public bool IsUnavailable => IsFailed && !HasProgress;

    public bool IsOutOfDate => HasProgress && (IsFailed || Status.IsRetry);

    public bool IsUpToDate => HasProgress && !IsOutOfDate;

    public bool IsAwaitingProgress => !HasProgress && !IsFailed && !IsEmpty;

    public bool IsCompletionUnknown => !HasProgress && !IsEmpty;

    public bool ShowsEmptyNotice => IsEmpty && !IsDismissed;

    public bool ShowsUnavailableNotice => IsUnavailable && !IsDismissed;

    public bool ShowsOutOfDateNotice => IsOutOfDate && ShowsFailureNotice;

    public bool ShowsFailureNotice => IsFailed && !IsDismissed;

    public bool ShowsNotice => ShowsEmptyNotice || ShowsFailureNotice;

    public string UpdatedText
    {
        get
        {
            var loadedAt = Status.LoadedAt?.ToLocalTime().ToString("t", TranslationProvider.Culture);

            return string.Format(Strings.scenario_progress_updated.CurrentValue, loadedAt);
        }
    }

    public string NoticeTitle => GetNoticeTitle();

    public string NoticeDescription => GetNoticeDescription();

    private bool IsFailed => Status.State is ScenarioProgressState.Failed;

    private bool HasDetails => Status.Exception is not null;

    [RelayCommand]
    public Task Load()
    {
        return Task.Run(() => _scenarioDatabase.Load());
    }

    [RelayCommand(CanExecute = nameof(HasDetails))]
    private void ShowDetails()
    {
        LoadingOperation.RequestDetails(Status.Exception!);
    }

    [RelayCommand]
    private void Dismiss()
    {
        IsDismissed = true;
    }

    [RelayCommand]
    private void ShowNotice()
    {
        IsDismissed = false;
    }

    partial void OnIsDismissedChanged(bool value)
    {
        NotifyAllChanged();
    }

    partial void OnStatusChanged(ScenarioProgressStatus value)
    {
        var isLoaded = value.State is ScenarioProgressState.Loaded;

        IsDismissed = false;
        IsJustUpdated = isLoaded;

        NotifyAllChanged();
        ShowDetailsCommand.NotifyCanExecuteChanged();

        if (isLoaded)
        {
            _ = HideUpdatedLater(value);
        }
    }

    private async Task HideUpdatedLater(ScenarioProgressStatus status)
    {
        await Task.Delay(UpdatedDisplayTime).ConfigureAwait(false);

        _dispatcher.Post(() =>
        {
            var isSameUpdate = ReferenceEquals(Status, status);

            if (isSameUpdate)
            {
                IsJustUpdated = false;
            }
        });
    }

    private void OnStatusChanged()
    {
        _dispatcher.Post(() => Status = _scenarioDatabase.Status);
    }

    private void OnCultureChanged(object? sender, CultureInfo culture)
    {
        NotifyAllChanged();
    }

    private void NotifyAllChanged()
    {
        OnPropertyChanged(string.Empty);
    }

    private string GetNoticeTitle()
    {
        if (IsEmpty)
        {
            return Strings.scenario_progress_empty.CurrentValue;
        }

        var title = IsOutOfDate ? Strings.scenario_progress_update_failed : Strings.scenario_progress_failed;

        return title.CurrentValue;
    }

    private string GetNoticeDescription()
    {
        if (IsEmpty)
        {
            return Strings.scenario_progress_empty_description.CurrentValue;
        }

        return IsOutOfDate ? DescribeEarlierProgress() : DescribeFailure();
    }

    private string DescribeFailure()
    {
        var description = Status.Exception switch
        {
            UnauthorizedAccessException => Strings.error_access_denied,
            IOException => Strings.scenario_progress_failed_description,
            _ => Strings.scenario_progress_unreadable,
        };

        return description.CurrentValue;
    }

    private string DescribeEarlierProgress()
    {
        if (Status.RecordedAt is not {} recordedAt)
        {
            return Strings.scenario_progress_earlier.CurrentValue;
        }

        var culture = TranslationProvider.Culture;
        var localTime = recordedAt.ToLocalTime();
        var isThisYear = localTime.Year == DateTime.Now.Year;
        var date = localTime.ToString(isThisYear ? "M" : "D", culture);
        var time = localTime.ToString("t", culture);

        return string.Format(Strings.scenario_progress_recorded.CurrentValue, date, time);
    }
}
