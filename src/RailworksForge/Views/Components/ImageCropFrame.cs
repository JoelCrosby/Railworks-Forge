using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;

using RailworksForge.Services;

namespace RailworksForge.Views.Components;

// Shows the whole source image with the route frame over it. The frame only slides along the source's longer side, so
// dragging and the arrow keys move a single position between 0 and 1.
public class ImageCropFrame : Control
{
    private const double KeyStep = 0.05;

    private static readonly IBrush ShadeBrush = new ImmutableSolidColorBrush(Color.FromArgb(140, 10, 10, 14));
    private static readonly IPen FramePen = new ImmutablePen(Brushes.White, 2);
    private static readonly IPen FrameOutlinePen = new ImmutablePen(new ImmutableSolidColorBrush(Color.FromArgb(90, 0, 0, 0)), 4);

    public static readonly StyledProperty<Bitmap?> SourceProperty =
        AvaloniaProperty.Register<ImageCropFrame, Bitmap?>(nameof(Source));

    public static readonly StyledProperty<double> PositionProperty =
        AvaloniaProperty.Register<ImageCropFrame, double>(nameof(Position), 0.5, defaultBindingMode: BindingMode.TwoWay);

    private Point? _dragStart;
    private double _dragStartPosition;

    static ImageCropFrame()
    {
        AffectsRender<ImageCropFrame>(SourceProperty, PositionProperty);
        FocusableProperty.OverrideDefaultValue<ImageCropFrame>(true);
        CursorProperty.OverrideDefaultValue<ImageCropFrame>(new Cursor(StandardCursorType.SizeAll));
    }

    public Bitmap? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public double Position
    {
        get => GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Source is not { } source)
        {
            return;
        }

        var imageBounds = GetImageBounds(source);
        var frame = GetFrameBounds(source, imageBounds);

        context.DrawImage(source, imageBounds);

        var shadeAbove = new Rect(imageBounds.Left, imageBounds.Top, imageBounds.Width, frame.Top - imageBounds.Top);
        var shadeBelow = new Rect(imageBounds.Left, frame.Bottom, imageBounds.Width, imageBounds.Bottom - frame.Bottom);
        var shadeLeft = new Rect(imageBounds.Left, frame.Top, frame.Left - imageBounds.Left, frame.Height);
        var shadeRight = new Rect(frame.Right, frame.Top, imageBounds.Right - frame.Right, frame.Height);

        context.FillRectangle(ShadeBrush, shadeAbove);
        context.FillRectangle(ShadeBrush, shadeBelow);
        context.FillRectangle(ShadeBrush, shadeLeft);
        context.FillRectangle(ShadeBrush, shadeRight);

        var outline = frame.Deflate(1);

        context.DrawRectangle(null, FrameOutlinePen, outline);
        context.DrawRectangle(null, FramePen, outline);

        if (IsFocused)
        {
            context.DrawRectangle(null, FramePen, outline.Deflate(4));
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        _dragStart = e.GetPosition(this);
        _dragStartPosition = Position;
        e.Pointer.Capture(this);
        Focus();
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        if (_dragStart is not { } start || Source is not { } source)
        {
            return;
        }

        var imageBounds = GetImageBounds(source);
        var frame = GetFrameBounds(source, imageBounds);
        var horizontalSlack = imageBounds.Width - frame.Width;
        var verticalSlack = imageBounds.Height - frame.Height;
        var slidesHorizontally = horizontalSlack > verticalSlack;
        var slack = slidesHorizontally ? horizontalSlack : verticalSlack;

        if (slack <= 0)
        {
            return;
        }

        var current = e.GetPosition(this);
        var distance = slidesHorizontally ? current.X - start.X : current.Y - start.Y;

        Position = Math.Clamp(_dragStartPosition + distance / slack, 0, 1);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        _dragStart = null;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);

        _dragStart = null;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        var step = e.Key switch
        {
            Key.Up or Key.Left => -KeyStep,
            Key.Down or Key.Right => KeyStep,
            _ => 0,
        };

        if (step is 0)
        {
            return;
        }

        Position = Math.Clamp(Position + step, 0, 1);
        e.Handled = true;
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        InvalidateVisual();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        InvalidateVisual();
    }

    private Rect GetImageBounds(Bitmap source)
    {
        var sourceSize = source.Size;
        var scale = Math.Min(Bounds.Width / sourceSize.Width, Bounds.Height / sourceSize.Height);
        var width = sourceSize.Width * scale;
        var height = sourceSize.Height * scale;

        return new Rect((Bounds.Width - width) / 2, (Bounds.Height - height) / 2, width, height);
    }

    private Rect GetFrameBounds(Bitmap source, Rect imageBounds)
    {
        var crop = RouteImageFrame.GetCrop(source.PixelSize, Position);
        var scale = imageBounds.Width / source.PixelSize.Width;

        return new Rect(
            imageBounds.Left + crop.X * scale,
            imageBounds.Top + crop.Y * scale,
            crop.Width * scale,
            crop.Height * scale);
    }
}
