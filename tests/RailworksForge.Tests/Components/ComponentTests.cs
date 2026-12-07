using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

using CommunityToolkit.Mvvm.Input;

using RailworksForge.Core.Content;
using RailworksForge.Views.Components;

namespace RailworksForge.Tests.Components;

[Collection(ComponentSession.CollectionName)]
public class ComponentTests
{
    [Fact]
    public Task SelectionToolbar_IsOnlyVisibleWithASelection()
    {
        return ComponentSession.Run(() =>
        {
            var toolbar = new SelectionToolbar();

            Assert.False(toolbar.IsVisible);

            toolbar.SelectedCount = 2;

            Assert.True(toolbar.IsVisible);

            toolbar.SelectedCount = 0;

            Assert.False(toolbar.IsVisible);
        });
    }

    [Fact]
    public Task SelectionToolbar_ClearButtonRunsTheClearCommand()
    {
        return ComponentSession.Run(() =>
        {
            var cleared = 0;
            var toolbar = new SelectionToolbar
            {
                SelectedCount = 1,
                ClearText = "Clear selection",
                ClearCommand = new RelayCommand(() => cleared++),
            };

            Show(toolbar);

            var clearButton = FindButton(toolbar, "Clear selection");

            clearButton.Command!.Execute(null);

            Assert.Equal(1, cleared);
        });
    }

    [Fact]
    public Task PendingChangesBar_ButtonsRunTheirCommands()
    {
        return ComponentSession.Run(() =>
        {
            var applied = 0;
            var discarded = 0;
            var bar = new PendingChangesBar
            {
                ApplyText = "Save",
                DiscardText = "Discard",
                ApplyCommand = new RelayCommand(() => applied++),
                DiscardCommand = new RelayCommand(() => discarded++),
            };

            Show(bar);

            FindButton(bar, "Save").Command!.Execute(null);
            FindButton(bar, "Discard").Command!.Execute(null);

            Assert.Equal(1, applied);
            Assert.Equal(1, discarded);
        });
    }

    [Fact]
    public Task BreadcrumbItem_MarksTheCurrentAndDirtyCrumbs()
    {
        return ComponentSession.Run(() =>
        {
            var crumb = new BreadcrumbItem { IsCurrent = true, IsDirty = true };

            Assert.Contains(":current", crumb.Classes);
            Assert.Contains(":dirty", crumb.Classes);

            crumb.IsDirty = false;

            Assert.DoesNotContain(":dirty", crumb.Classes);
        });
    }

    [Fact]
    public Task BreadcrumbItem_NavigatesThroughItsCommand()
    {
        return ComponentSession.Run(() =>
        {
            var navigated = 0;
            var crumb = new BreadcrumbItem { Text = "Routes", Command = new RelayCommand(() => navigated++) };

            Show(crumb);

            var button = crumb.GetVisualDescendants().OfType<Button>().Single();

            button.Command!.Execute(null);

            Assert.Equal(1, navigated);
        });
    }

    [Fact]
    public Task SectionHeader_ShowsTheCountOnlyWhenGiven()
    {
        return ComponentSession.Run(() =>
        {
            var header = new SectionHeader { Title = "Services" };

            Show(header);

            var badge = header.GetVisualDescendants().OfType<Badge>().Single();

            Assert.False(badge.IsVisible);

            header.Count = 12;
            Dispatcher.UIThread.RunJobs();

            Assert.True(badge.IsVisible);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task SearchBox_TakesCtrlFOnlyWhenItIsTheShortcutTarget(bool isShortcutTarget)
    {
        return ComponentSession.Run(() =>
        {
            var searchBox = new SearchBox { IsShortcutTarget = isShortcutTarget };
            var other = new Button { Content = "Other" };
            var window = Show(new StackPanel { Children = { other, searchBox } });

            other.Focus();
            window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, "f");

            var textBox = searchBox.GetVisualDescendants().OfType<TextBox>().Single();

            Assert.Equal(isShortcutTarget, textBox.IsFocused);
        });
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public Task EveryComponent_RendersInBothThemes(string theme)
    {
        return ComponentSession.Run(() =>
        {
            var variant = theme == "Dark" ? ThemeVariant.Dark : ThemeVariant.Light;
            var components = new Control[]
            {
                new Badge { Content = "Standard" },
                new IconLabel { Text = "Open folder" },
                new MarkerLabel { Text = "English", IsMarked = true },
                new PageHeader { Title = "Scenario", Description = "Description" },
                new SectionHeader { Title = "Services", Count = 3 },
                new SearchBox { Placeholder = "Search", ShortcutHint = "Ctrl F" },
                new SelectionToolbar { SelectedCount = 1, SelectionText = "1 selected" },
                new PendingChangesBar { Summary = "1 unsaved change", ApplyText = "Save" },
                new EmptyState { Title = "Nothing here", Hint = "Pick a folder" },
                new Thumbnail { Width = 92, Height = 52 },
                new RouteCard { Title = "Route", Width = 248 },
                new RouteCard { Title = "Route", Classes = { "compact" } },
                new BreadcrumbItem { Text = "Routes", IsCurrent = true },
                new SettingsSection { Title = "Appearance", Content = new SettingsRow { Title = "Theme" } },
                new TaskIndicator { Label = "Loading" },
                new BlueprintSummary { Provider = "DTG", Product = "WCML", BlueprintId = @"RailVehicles\Class390.xml" },
                new AcquisitionStateIcon(),
                new SourceBadge { Source = ContentSource.Dlc, Text = "DLC" },
                new LoadingSpinner(),
            };
            var panel = new StackPanel();

            panel.Children.AddRange(components);

            var window = Show(panel);

            window.RequestedThemeVariant = variant;
            Dispatcher.UIThread.RunJobs();

            var frame = window.CaptureRenderedFrame();
            var unstyled = components.Where(component => component is TemplatedControl { Template: null }).ToList();

            Assert.NotNull(frame);
            Assert.Empty(unstyled);
        });
    }

    [Fact]
    public Task SourceBadge_IsHiddenWithoutASource()
    {
        return ComponentSession.Run(() =>
        {
            var badge = new SourceBadge { Text = "DLC" };

            Show(badge);

            Assert.False(badge.IsVisible);

            badge.Source = ContentSource.Workshop;

            Assert.True(badge.IsVisible);
        });
    }

    [Fact]
    public Task SourceBadge_IsAnIconOnlyCircleWithoutText()
    {
        return ComponentSession.Run(() =>
        {
            var iconOnly = new SourceBadge { Source = ContentSource.Dlc };
            var labelled = new SourceBadge { Source = ContentSource.Dlc, Text = "DLC · Settle to Carlisle" };
            var panel = new StackPanel { Children = { iconOnly, labelled } };

            Show(panel);

            Assert.Equal(22, iconOnly.Bounds.Width);
            Assert.True(labelled.Bounds.Width > 100);
        });
    }

    [Fact]
    public Task SourceBadge_ShowsTheSteamLogoOnlyForDlc()
    {
        return ComponentSession.Run(() =>
        {
            var dlc = new SourceBadge { Source = ContentSource.Dlc };
            var workshop = new SourceBadge { Source = ContentSource.Workshop };
            var panel = new StackPanel { Children = { dlc, workshop } };

            Show(panel);

            var dlcSteamIcon = FindNamed<PathIcon>(dlc, "PART_SteamIcon");
            var dlcLucideIcon = FindNamed<Control>(dlc, "PART_Icon");
            var workshopSteamIcon = FindNamed<PathIcon>(workshop, "PART_SteamIcon");
            var workshopLucideIcon = FindNamed<Control>(workshop, "PART_Icon");

            Assert.True(dlcSteamIcon.IsVisible);
            Assert.NotNull(dlcSteamIcon.Data);
            Assert.False(dlcLucideIcon.IsVisible);
            Assert.False(workshopSteamIcon.IsVisible);
            Assert.True(workshopLucideIcon.IsVisible);
        });
    }

    [Fact]
    public Task IconLabel_IconDataReplacesTheLucideIcon()
    {
        return ComponentSession.Run(() =>
        {
            var geometry = Geometry.Parse("M0,0 L24,0 L24,24 Z");
            var lucide = new IconLabel { Text = "Open in browser" };
            var shape = new IconLabel { Text = "View on Steam", IconData = geometry };
            var trailing = new IconLabel { Text = "View on Steam", IconData = geometry, Classes = { "trailing" } };
            var panel = new StackPanel { Children = { lucide, shape, trailing } };

            Show(panel);

            Assert.True(FindNamed<Control>(lucide, "PART_Icon").IsVisible);
            Assert.False(FindNamed<PathIcon>(lucide, "PART_PathIcon").IsVisible);

            foreach (var label in new[] { shape, trailing })
            {
                var pathIcon = FindNamed<PathIcon>(label, "PART_PathIcon");

                Assert.False(FindNamed<Control>(label, "PART_Icon").IsVisible);
                Assert.True(pathIcon.IsVisible);
                Assert.Same(geometry, pathIcon.Data);
            }
        });
    }

    [Fact]
    public Task PageHeader_DisabledImageAction_LeavesTheThumbnailUncovered()
    {
        return ComponentSession.Run(() =>
        {
            var header = new PageHeader
            {
                Title = "Highland Line",
                ImageCommandText = "Change image",
                ImageCommand = new RelayCommand(() => { }, () => false),
            };

            Show(header);

            var imageAction = header.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("thumbnail-action"));
            var presenter = imageAction.GetVisualDescendants().OfType<ContentPresenter>().First(child => child.Name == "PART_ContentPresenter");
            var background = Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background);

            Assert.False(imageAction.IsEffectivelyEnabled);
            Assert.Equal(0, background.Color.A);
            Assert.Equal(1, imageAction.Opacity);
        });
    }

    private static Window Show(Control content)
    {
        var window = new Window { Width = 1200, Height = 900, Content = content };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        return window;
    }

    private static Button FindButton(Control root, string content)
    {
        return root.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, content));
    }

    private static T FindNamed<T>(Control root, string name) where T : Control
    {
        return root.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
    }
}
