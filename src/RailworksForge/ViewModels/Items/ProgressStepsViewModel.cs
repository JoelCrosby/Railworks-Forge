using System.Collections.Generic;
using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

namespace RailworksForge.ViewModels;

// The steps of a long load and how far the current one has got, shown by the ProgressSteps component.
public partial class ProgressStepsViewModel : ObservableObject
{
    private int _lastIndex = -1;
    private int _lastCompleted;

    public ObservableCollection<ProgressStepViewModel> Steps { get; } = [];

    // Shown over the steps when they belong to something with a name, such as the package being installed.
    [ObservableProperty]
    public partial string Heading { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int Percentage { get; private set; }

    // True while the current step has no count to measure it by, so the bar shows activity rather than sitting at 0.
    [ObservableProperty]
    public partial bool IsIndeterminate { get; private set; }

    public void Reset(IEnumerable<string> titles)
    {
        Steps.Clear();

        foreach (var title in titles)
        {
            Steps.Add(new ProgressStepViewModel(title));
        }

        Heading = string.Empty;
        Percentage = 0;
        IsIndeterminate = false;
        _lastIndex = -1;
        _lastCompleted = 0;
    }

    // The step at index becomes the one in progress: those before it are done and those after it still to come. Work
    // done in parallel can report out of order, and an older count would move the bar backwards, so it is ignored. A
    // count of 0 always starts the step again, so a retried load isn't held back by the one that failed.
    public void Show(int index, int completed, int total, string detail)
    {
        var isOlderUpdate = index == _lastIndex && completed != 0 && completed < _lastCompleted;

        if (isOlderUpdate || index < 0 || index >= Steps.Count)
        {
            return;
        }

        _lastIndex = index;
        _lastCompleted = completed;
        Percentage = total > 0 ? (int)(100L * completed / total) : 0;
        IsIndeterminate = total <= 0;

        for (var position = 0; position < Steps.Count; position++)
        {
            var step = Steps[position];

            step.State = position < index ? ProgressStepState.Done
                : position == index ? ProgressStepState.Active
                : ProgressStepState.Pending;

            if (position == index)
            {
                step.Detail = detail;
            }
        }
    }

    public void Complete()
    {
        foreach (var step in Steps)
        {
            step.State = ProgressStepState.Done;
        }

        Percentage = 100;
        IsIndeterminate = false;
    }
}
