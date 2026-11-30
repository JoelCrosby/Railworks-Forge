using System.Collections.ObjectModel;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;

using RailworksForge.Views.Components;

namespace RailworksForge.Tests.Components;

[Collection(ComponentSession.CollectionName)]
public class VirtualizingUniformWrapPanelTests
{
    private const double CardHeight = 100;

    [Fact]
    public Task Panel_StretchesColumnsToFillTheWidth()
    {
        return ComponentSession.Run(() =>
        {
            var (listBox, panel) = Show(itemCount: 5, width: 1000, height: 800);

            var rowHeight = listBox.ContainerFromIndex(0)!.Bounds.Height;
            var firstRowEnd = listBox.ContainerFromIndex(2)!.Bounds.Right;
            var secondRow = listBox.ContainerFromIndex(3)!.Bounds;

            Assert.Equal(1000, firstRowEnd, 3);
            Assert.Equal(0, secondRow.X);
            Assert.Equal(rowHeight + 16, secondRow.Y);
            Assert.Equal(rowHeight * 2 + 16, panel.DesiredSize.Height);
        });
    }

    [Fact]
    public Task Panel_OnlyCreatesContainersForRowsInView()
    {
        return ComponentSession.Run(() =>
        {
            var (listBox, panel) = Show(itemCount: 300, width: 1000, height: 600);

            var rowHeight = listBox.ContainerFromIndex(0)!.Bounds.Height;
            var realized = panel.Children.Count(container => container.IsVisible);
            var visibleRowsWithBuffer = (int)Math.Ceiling(600 / (rowHeight + 16)) + 2;

            Assert.InRange(realized, 3, 3 * visibleRowsWithBuffer);
            Assert.Equal(100 * rowHeight + 99 * 16, panel.DesiredSize.Height, 3);
        });
    }

    [Fact]
    public Task ScrollIntoView_RealisesTheItemAndRecyclesThoseScrolledPast()
    {
        return ComponentSession.Run(() =>
        {
            var (listBox, _) = Show(itemCount: 300, width: 1000, height: 600);

            listBox.ScrollIntoView(299);
            Dispatcher.UIThread.RunJobs();

            var last = listBox.ContainerFromIndex(299);

            Assert.NotNull(last);
            Assert.True(last.IsVisible);
            Assert.Null(listBox.ContainerFromIndex(0));
            Assert.Equal(299, listBox.IndexFromContainer(last));
        });
    }

    [Fact]
    public Task ItemsChanging_ShowsTheNewItemsAndHidesTheRest()
    {
        return ComponentSession.Run(() =>
        {
            var (listBox, panel) = Show(itemCount: 300, width: 1000, height: 600);
            var items = (ObservableCollection<string>)listBox.ItemsSource!;

            items.Clear();
            items.Add("Searched 0");
            items.Add("Searched 1");
            Dispatcher.UIThread.RunJobs();

            var visible = panel.Children.Where(container => container.IsVisible).ToList();

            Assert.Equal(2, visible.Count);
            Assert.Equal("Searched 0", listBox.ContainerFromIndex(0)!.DataContext);
            Assert.Equal("Searched 1", listBox.ContainerFromIndex(1)!.DataContext);
        });
    }

    [Fact]
    public Task DownArrow_MovesSelectionToTheSameColumnInTheNextRow()
    {
        return ComponentSession.Run(() =>
        {
            var (listBox, _) = Show(itemCount: 300, width: 1000, height: 600);

            var window = TopLevel.GetTopLevel(listBox)!;

            listBox.SelectedIndex = 1;
            listBox.ContainerFromIndex(1)!.Focus();
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(4, listBox.SelectedIndex);
        });
    }

    private static (ListBox ListBox, VirtualizingUniformWrapPanel Panel) Show(
        int itemCount,
        double width,
        double height)
    {
        var names = Enumerable.Range(0, itemCount).Select(index => $"Card {index}");
        var listBox = new ListBox
        {
            ItemsSource = new ObservableCollection<string>(names),
            ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingUniformWrapPanel
            {
                MinItemWidth = 240,
                ColumnSpacing = 16,
                RowSpacing = 16,
            }),
            ItemTemplate = new FuncDataTemplate<string>((_, _) => new Border { Height = CardHeight }),
            Padding = new Thickness(0),
        };
        var window = new Window { Width = width, Height = height, Content = listBox };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        var panel = (VirtualizingUniformWrapPanel)listBox.ItemsPanelRoot!;

        return (listBox, panel);
    }
}
