using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class DuplicateScenarioViewModelTests
{
    private readonly DuplicateScenarioViewModel _dialog = new(TestData.Scenario("Night Freight"));

    [Fact]
    public void SuggestsANameBasedOnTheOriginal()
    {
        var defaultName = string.Format(Strings.duplicate_scenario_default_name.CurrentValue, "Night Freight");

        Assert.Equal(defaultName, _dialog.Name);
        Assert.Equal(string.Format(Strings.duplicate_scenario_hint.CurrentValue, "Night Freight"), _dialog.Hint);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Duplicate_NeedsAName(string name)
    {
        _dialog.Name = name;

        Assert.False(_dialog.DuplicateCommand.CanExecute(null));
    }

    [Fact]
    public void Duplicate_ClosesWithTheTrimmedName()
    {
        object? result = null;
        _dialog.CloseRequested += closed => result = closed;

        _dialog.Name = "  Night Freight, wet rails  ";
        _dialog.DuplicateCommand.Execute(null);

        Assert.Equal("Night Freight, wet rails", result);
    }
}
