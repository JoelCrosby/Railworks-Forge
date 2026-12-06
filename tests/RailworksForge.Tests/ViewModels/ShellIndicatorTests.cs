using System.ComponentModel;
using System.Globalization;

using Echoes;

using NSubstitute;

using RailworksForge.Core.Config;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class ShellIndicatorTests
{
    [Fact]
    public void StatusBar_ShowsTheCurrentPagesStatus()
    {
        var navigation = Substitute.For<INavigationService>();
        var statusBar = new StatusBarViewModel(navigation, new ScenarioProgressViewModel(Fakes.ScenarioDatabase(), Fakes.ImmediateDispatcher()));
        var page = new StatusPage("12 services");

        navigation.CurrentPage.Returns(page);
        navigation.PropertyChanged += Raise.Event<PropertyChangedEventHandler>(navigation, new PropertyChangedEventArgs(nameof(INavigationService.CurrentPage)));

        Assert.Equal("12 services", statusBar.StatusText);
    }

    [Fact]
    public void StatusBar_FollowsTheStatusOfThePageItShows()
    {
        var navigation = Substitute.For<INavigationService>();
        var statusBar = new StatusBarViewModel(navigation, new ScenarioProgressViewModel(Fakes.ScenarioDatabase(), Fakes.ImmediateDispatcher()));
        var page = new StatusPage("12 services");
        var changed = new List<string?>();

        navigation.CurrentPage.Returns(page);
        navigation.PropertyChanged += Raise.Event<PropertyChangedEventHandler>(navigation, new PropertyChangedEventArgs(nameof(INavigationService.CurrentPage)));
        statusBar.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        page.Update("12 services · 2 selected");

        Assert.Contains(nameof(StatusBarViewModel.StatusText), changed);
        Assert.Equal("12 services · 2 selected", statusBar.StatusText);
    }

    private sealed class StatusPage(string status) : ViewModelBase
    {
        private string _status = status;

        public override string StatusText => _status;

        public void Update(string status)
        {
            _status = status;
            OnPropertyChanged(nameof(StatusText));
        }
    }
}
