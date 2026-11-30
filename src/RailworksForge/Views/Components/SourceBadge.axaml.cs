using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;

using RailworksForge.Core.Content;

namespace RailworksForge.Views.Components;

[PseudoClasses(IconOnlyClass)]
public class SourceBadge : TemplatedControl
{
    private const string IconOnlyClass = ":icon-only";

    public static readonly StyledProperty<ContentSource> SourceProperty =
        AvaloniaProperty.Register<SourceBadge, ContentSource>(nameof(Source));

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<SourceBadge, string?>(nameof(Text));

    public ContentSource Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public SourceBadge()
    {
        UpdateIconOnly();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TextProperty)
        {
            UpdateIconOnly();
        }
    }

    private void UpdateIconOnly()
    {
        PseudoClasses.Set(IconOnlyClass, string.IsNullOrEmpty(Text));
    }
}
