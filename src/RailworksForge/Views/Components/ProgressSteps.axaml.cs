using System.Collections.Generic;
using System.Windows.Input;

using Avalonia;
using Avalonia.Controls.Primitives;

using RailworksForge.ViewModels;

namespace RailworksForge.Views.Components;

// A load shown as its steps, each done, in progress or still to come, over a bar for the current step and an
// optional button to cancel it. A load with one step lists just that step.
public class ProgressSteps : TemplatedControl
{
    public static readonly StyledProperty<string?> HeadingProperty =
        AvaloniaProperty.Register<ProgressSteps, string?>(nameof(Heading));

    public static readonly StyledProperty<IEnumerable<ProgressStepViewModel>?> StepsProperty =
        AvaloniaProperty.Register<ProgressSteps, IEnumerable<ProgressStepViewModel>?>(nameof(Steps));

    public static readonly StyledProperty<int> PercentageProperty =
        AvaloniaProperty.Register<ProgressSteps, int>(nameof(Percentage));

    public static readonly StyledProperty<bool> IsIndeterminateProperty =
        AvaloniaProperty.Register<ProgressSteps, bool>(nameof(IsIndeterminate));

    public static readonly StyledProperty<ICommand?> CancelCommandProperty =
        AvaloniaProperty.Register<ProgressSteps, ICommand?>(nameof(CancelCommand));

    public string? Heading
    {
        get => GetValue(HeadingProperty);
        set => SetValue(HeadingProperty, value);
    }

    public IEnumerable<ProgressStepViewModel>? Steps
    {
        get => GetValue(StepsProperty);
        set => SetValue(StepsProperty, value);
    }

    public int Percentage
    {
        get => GetValue(PercentageProperty);
        set => SetValue(PercentageProperty, value);
    }

    public bool IsIndeterminate
    {
        get => GetValue(IsIndeterminateProperty);
        set => SetValue(IsIndeterminateProperty, value);
    }

    public ICommand? CancelCommand
    {
        get => GetValue(CancelCommandProperty);
        set => SetValue(CancelCommandProperty, value);
    }
}
