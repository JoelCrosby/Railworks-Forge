using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;

namespace RailworksForge.Views.Components;

// Lays items out in equal-width columns that stretch to fill each row, like a uniform wrap panel, but only creates
// containers for the rows in view and one row either side, so a long list costs the same to show as a short one.
// Every item is given the height of the tallest one measured, which suits cards of a fixed size.
public class VirtualizingUniformWrapPanel : VirtualizingPanel
{
    private const int BufferRows = 1;

    public static readonly StyledProperty<double> MinItemWidthProperty =
        AvaloniaProperty.Register<VirtualizingUniformWrapPanel, double>(nameof(MinItemWidth), 240);

    public static readonly StyledProperty<double> ColumnSpacingProperty =
        AvaloniaProperty.Register<VirtualizingUniformWrapPanel, double>(nameof(ColumnSpacing));

    public static readonly StyledProperty<double> RowSpacingProperty =
        AvaloniaProperty.Register<VirtualizingUniformWrapPanel, double>(nameof(RowSpacing));

    private readonly Dictionary<int, Control> _realized = [];
    private readonly Dictionary<Control, object> _recycleKeys = [];
    private readonly Dictionary<object, Stack<Control>> _recycled = [];

    private Rect _viewport;
    private int _columns = 1;
    private double _itemWidth;
    private double _itemHeight;
    private int _firstRealized = -1;
    private int _lastRealized = -1;

    static VirtualizingUniformWrapPanel()
    {
        AffectsMeasure<VirtualizingUniformWrapPanel>(MinItemWidthProperty, ColumnSpacingProperty, RowSpacingProperty);
    }

    public VirtualizingUniformWrapPanel()
    {
        EffectiveViewportChanged += OnEffectiveViewportChanged;
    }

    public double MinItemWidth
    {
        get => GetValue(MinItemWidthProperty);
        set => SetValue(MinItemWidthProperty, value);
    }

    public double ColumnSpacing
    {
        get => GetValue(ColumnSpacingProperty);
        set => SetValue(ColumnSpacingProperty, value);
    }

    public double RowSpacing
    {
        get => GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var items = Items;
        var width = double.IsInfinity(availableSize.Width) ? FallbackWidth(items.Count) : availableSize.Width;
        var columns = GetColumnCount(width);
        var itemWidth = GetItemWidth(width, columns);
        var hasWidthChanged = Math.Abs(itemWidth - _itemWidth) > 0.5;

        _columns = columns;
        _itemWidth = itemWidth;

        if (hasWidthChanged)
        {
            _itemHeight = 0;
        }

        if (items.Count == 0)
        {
            RecycleAll();

            return new Size(width, 0);
        }

        EnsureItemHeight(items);

        var (first, last) = GetRealizationRange(items.Count);

        RecycleOutside(first, last);

        for (var index = first; index <= last; index++)
        {
            GetOrRealize(index, items[index]);
        }

        foreach (var container in _realized.Values)
        {
            container.Measure(new Size(_itemWidth, double.PositiveInfinity));
            _itemHeight = Math.Max(_itemHeight, container.DesiredSize.Height);
        }

        _firstRealized = first;
        _lastRealized = last;

        var rows = GetRowCount(items.Count);
        var height = rows * _itemHeight + Math.Max(rows - 1, 0) * RowSpacing;

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var (index, container) in _realized)
        {
            container.Arrange(GetItemRect(index));
        }

        return finalSize;
    }

    protected override Control? ScrollIntoView(int index)
    {
        var items = Items;
        var isInRange = index >= 0 && index < items.Count;
        var hasBeenMeasured = _itemWidth > 0;

        if (!isInRange || !hasBeenMeasured)
        {
            return null;
        }

        var container = GetOrRealize(index, items[index]);

        container.Measure(new Size(_itemWidth, double.PositiveInfinity));
        container.Arrange(GetItemRect(index));
        container.BringIntoView();

        return container;
    }

    protected override Control? ContainerFromIndex(int index)
    {
        return _realized.GetValueOrDefault(index);
    }

    protected override int IndexFromContainer(Control container)
    {
        foreach (var (index, realized) in _realized)
        {
            if (ReferenceEquals(realized, container))
            {
                return index;
            }
        }

        return -1;
    }

    protected override IEnumerable<Control> GetRealizedContainers()
    {
        return _realized.OrderBy(pair => pair.Key).Select(pair => pair.Value);
    }

    protected override IInputElement? GetControl(NavigationDirection direction, IInputElement? from, bool wrap)
    {
        var count = Items.Count;

        if (count == 0)
        {
            return null;
        }

        var fromIndex = FindContainerIndex(from);
        var pageSize = _columns * GetVisibleRowCount();
        var target = fromIndex < 0 ? 0 : direction switch
        {
            NavigationDirection.Left => fromIndex - 1,
            NavigationDirection.Right => fromIndex + 1,
            NavigationDirection.Up => fromIndex - _columns,
            NavigationDirection.Down => fromIndex + _columns,
            NavigationDirection.First => 0,
            NavigationDirection.Last => count - 1,
            NavigationDirection.PageUp => Math.Max(fromIndex - pageSize, 0),
            NavigationDirection.PageDown => Math.Min(fromIndex + pageSize, count - 1),
            _ => -1,
        };
        var isInRange = target >= 0 && target < count;

        return isInRange ? ScrollIntoView(target) : null;
    }

    protected override void OnItemsChanged(IReadOnlyList<object?> items, NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(items, e);
        RecycleAll();
        InvalidateMeasure();
    }

    protected override void OnItemsControlChanged(ItemsControl? oldValue)
    {
        base.OnItemsControlChanged(oldValue);
        RemoveInternalChildRange(0, Children.Count);
        _realized.Clear();
        _recycleKeys.Clear();
        _recycled.Clear();
        InvalidateMeasure();
    }

    // Measuring on every scroll step would be wasted unless a row enters or leaves the realised range.
    private void OnEffectiveViewportChanged(object? sender, EffectiveViewportChangedEventArgs e)
    {
        _viewport = e.EffectiveViewport;

        var count = Items.Count;

        if (count == 0)
        {
            return;
        }

        var (first, last) = GetRealizationRange(count);
        var hasRangeChanged = first != _firstRealized || last != _lastRealized;

        if (hasRangeChanged)
        {
            InvalidateMeasure();
        }
    }

    private void EnsureItemHeight(IReadOnlyList<object?> items)
    {
        if (_itemHeight > 0)
        {
            return;
        }

        var index = _realized.Count > 0 ? _realized.Keys.Min() : 0;
        var container = GetOrRealize(index, items[index]);

        container.Measure(new Size(_itemWidth, double.PositiveInfinity));
        _itemHeight = container.DesiredSize.Height;
    }

    // Before the panel has been arranged its viewport is empty, so the first rows are realised to measure from.
    private (int First, int Last) GetRealizationRange(int count)
    {
        var rows = GetRowCount(count);
        var rowStride = _itemHeight + RowSpacing;
        var hasViewport = _viewport.Height > 0 && rowStride > 0;
        var firstVisibleRow = hasViewport ? (int)Math.Floor(_viewport.Top / rowStride) : 0;
        var lastVisibleRow = hasViewport ? (int)Math.Floor(_viewport.Bottom / rowStride) : 0;
        var firstRow = Math.Clamp(firstVisibleRow - BufferRows, 0, rows - 1);
        var lastRow = Math.Clamp(lastVisibleRow + BufferRows, firstRow, rows - 1);

        return (firstRow * _columns, Math.Min((lastRow + 1) * _columns, count) - 1);
    }

    private Control GetOrRealize(int index, object? item)
    {
        if (_realized.TryGetValue(index, out var existing))
        {
            return existing;
        }

        var generator = ItemContainerGenerator!;
        var container = CreateOrReuseContainer(item, index);

        generator.PrepareItemContainer(container, item, index);
        generator.ItemContainerPrepared(container, item, index);
        _realized[index] = container;

        return container;
    }

    private Control CreateOrReuseContainer(object? item, int index)
    {
        var generator = ItemContainerGenerator!;

        if (!generator.NeedsContainer(item, index, out var recycleKey))
        {
            var ownContainer = (Control)item!;

            AddInternalChild(ownContainer);

            return ownContainer;
        }

        var key = recycleKey ?? typeof(object);

        if (_recycled.TryGetValue(key, out var pool) && pool.TryPop(out var recycled))
        {
            recycled.IsVisible = true;

            return recycled;
        }

        var container = generator.CreateContainer(item, index, recycleKey);

        _recycleKeys[container] = key;
        AddInternalChild(container);

        return container;
    }

    // The focused card is kept, so scrolling it out of view doesn't drop keyboard focus.
    private void RecycleOutside(int first, int last)
    {
        var outside = _realized
            .Where(pair => pair.Key < first || pair.Key > last)
            .Where(pair => !pair.Value.IsKeyboardFocusWithin)
            .ToList();

        foreach (var (index, container) in outside)
        {
            Recycle(index, container);
        }
    }

    private void RecycleAll()
    {
        foreach (var (index, container) in _realized.ToList())
        {
            Recycle(index, container);
        }

        _firstRealized = -1;
        _lastRealized = -1;
    }

    private void Recycle(int index, Control container)
    {
        _realized.Remove(index);
        ItemContainerGenerator!.ClearItemContainer(container);

        if (!_recycleKeys.TryGetValue(container, out var key))
        {
            RemoveInternalChild(container);

            return;
        }

        container.IsVisible = false;

        if (!_recycled.TryGetValue(key, out var pool))
        {
            pool = new Stack<Control>();
            _recycled[key] = pool;
        }

        pool.Push(container);
    }

    private int FindContainerIndex(IInputElement? from)
    {
        for (var control = from as Control; control is not null; control = control.Parent as Control)
        {
            var index = IndexFromContainer(control);

            if (index >= 0)
            {
                return index;
            }
        }

        return -1;
    }

    private Rect GetItemRect(int index)
    {
        var row = index / _columns;
        var column = index % _columns;
        var x = column * (_itemWidth + ColumnSpacing);
        var y = row * (_itemHeight + RowSpacing);

        return new Rect(x, y, _itemWidth, _itemHeight);
    }

    private int GetRowCount(int count)
    {
        return (count + _columns - 1) / _columns;
    }

    private int GetVisibleRowCount()
    {
        var rowStride = _itemHeight + RowSpacing;
        var visibleRows = rowStride > 0 ? (int)(_viewport.Height / rowStride) : 1;

        return Math.Max(visibleRows, 1);
    }

    private double FallbackWidth(int count)
    {
        var columns = Math.Max(count, 1);

        return columns * MinItemWidth + (columns - 1) * ColumnSpacing;
    }

    private int GetColumnCount(double width)
    {
        var fitting = (int)Math.Floor((width + ColumnSpacing) / (MinItemWidth + ColumnSpacing));

        return Math.Max(fitting, 1);
    }

    private double GetItemWidth(double width, int columns)
    {
        var spacing = ColumnSpacing * (columns - 1);

        return Math.Max((width - spacing) / columns, 0);
    }
}
