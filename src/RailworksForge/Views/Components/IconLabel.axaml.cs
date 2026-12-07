using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

using LucideAvalonia.Enum;

namespace RailworksForge.Views.Components;

[PseudoClasses(PathIconClass)]
public class IconLabel : TemplatedControl
{
    private const string PathIconClass = ":path-icon";

    public static readonly StyledProperty<LucideIconNames> IconProperty =
        AvaloniaProperty.Register<IconLabel, LucideIconNames>(nameof(Icon));

    // A filled shape, such as a brand logo, shown in place of the Lucide icon.
    public static readonly StyledProperty<Geometry?> IconDataProperty =
        AvaloniaProperty.Register<IconLabel, Geometry?>(nameof(IconData));

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<IconLabel, string?>(nameof(Text));

    public LucideIconNames Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public Geometry? IconData
    {
        get => GetValue(IconDataProperty);
        set => SetValue(IconDataProperty, value);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == IconDataProperty)
        {
            PseudoClasses.Set(PathIconClass, IconData is not null);
        }
    }
}
