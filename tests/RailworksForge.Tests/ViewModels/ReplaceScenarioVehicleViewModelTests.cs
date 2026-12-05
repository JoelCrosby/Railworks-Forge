using NSubstitute;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Vehicles;
using RailworksForge.Services;
using RailworksForge.Tests.Support;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Tests.ViewModels;

[Collection(GlobalStateCollection.Name)]
public class ReplaceScenarioVehicleViewModelTests
{
    private readonly IRouteVehicleService _routeVehicles = Substitute.For<IRouteVehicleService>();
    private readonly IVehicleIndex _index = Substitute.For<IVehicleIndex>();
    private readonly IDialogService _dialogs = Substitute.For<IDialogService>();
    private readonly Scenario _first = TestData.Scenario("1A01 Euston - Glasgow");
    private readonly Scenario _second = TestData.Scenario("1S96 Willesden - Shieldmuir");
    private readonly RollingStockEntry _replacement = Stock(@"RailVehicles\Class86.xml");
    private readonly ReplaceScenarioVehicleViewModel _dialog;

    public ReplaceScenarioVehicleViewModelTests()
    {
        var indexes = Substitute.For<IVehicleIndexService>();

        indexes.GetCurrentIndex().Returns(_index);
        _index.SearchAsync(default, default, default).ReturnsForAnyArgs(new VehicleSearchResult([_replacement], 1));
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(true);
        var route = TestData.Route();

        _dialog = new ReplaceScenarioVehicleViewModel(route, [_first, _second], _routeVehicles, indexes, _dialogs);
    }

    [Fact]
    public async Task Activate_ListsVehiclesThatAreNotInstalledFirstAndSelectsTheFirst()
    {
        var class90 = Usage("Class 90", isInstalled: true, _first);
        var class47 = Usage("Class 47", isInstalled: false, _first, _second);

        GivenUsage(class90, class47);

        await _dialog.Activate();

        Assert.Equal(["Class 47", "Class 90"], _dialog.Vehicles.Select(vehicle => vehicle.Name));
        Assert.Same(_dialog.Vehicles[0], _dialog.SelectedVehicle);
        Assert.Equal([_first, _second], _dialog.ScenarioChoices.Select(choice => choice.Scenario));
        Assert.All(_dialog.ScenarioChoices, choice => Assert.True(choice.IsIncluded));
        Assert.Equal([_replacement], _dialog.Replacements);
    }

    [Fact]
    public async Task SearchTerm_FiltersTheRouteVehicles()
    {
        GivenUsage(Usage("Class 90", isInstalled: true, _first), Usage("Class 47", isInstalled: true, _first));
        await _dialog.Activate();

        _dialog.SearchTerm = "47";

        Assert.Equal("Class 47", Assert.Single(_dialog.Vehicles).Name);
    }

    [Fact]
    public async Task Replace_NeedsAReplacementAndAtLeastOneScenario()
    {
        GivenUsage(Usage("Class 47", isInstalled: false, _first));
        await _dialog.Activate();

        Assert.False(_dialog.ReplaceCommand.CanExecute(null));

        _dialog.SelectedReplacement = _replacement;

        Assert.True(_dialog.ReplaceCommand.CanExecute(null));

        _dialog.IncludeAllScenariosCommand.Execute(false);

        Assert.False(_dialog.ReplaceCommand.CanExecute(null));
    }

    [Fact]
    public async Task Replace_IsUnavailableForTheSameVehicle()
    {
        GivenUsage(Usage("Class 47", isInstalled: true, _first));
        await _dialog.Activate();

        _dialog.SelectedReplacement = Stock(@"railvehicles/class47.xml");

        Assert.False(_dialog.ReplaceCommand.CanExecute(null));
    }

    [Fact]
    public async Task Replace_AsksFirstThenClosesWithTheIncludedScenarios()
    {
        var questions = new List<ConfirmationDialogViewModel>();
        _dialogs.Show(Arg.Do<ConfirmationDialogViewModel>(questions.Add)).Returns(true);
        GivenUsage(Usage("Class 47", isInstalled: false, _first, _second));
        await _dialog.Activate();
        _dialog.SelectedReplacement = _replacement;
        _dialog.ScenarioChoices[0].IsIncluded = false;
        object? result = null;
        _dialog.CloseRequested += value => result = value;

        await _dialog.ReplaceCommand.ExecuteAsync(null);

        var replacement = Assert.IsType<RouteVehicleReplacement>(result);
        var body = Assert.Single(questions).BodyText;

        Assert.Equal([_second], replacement.Scenarios);
        Assert.Same(_replacement, replacement.Replacement);
        Assert.Equal(@"RailVehicles\Class47.xml", replacement.Target.BlueprintId);
        var question = string.Format(Strings.replace_vehicle_confirm.CurrentValue, "Class 47", _replacement.Name, 1);

        Assert.Contains(question, body);
        Assert.Contains(_second.Name, body);
        Assert.DoesNotContain(_first.Name, body);
        Assert.Contains(Strings.replace_vehicle_confirm_backup.CurrentValue, body);
    }

    [Fact]
    public async Task Replace_NotConfirmed_KeepsTheDialogOpen()
    {
        _dialogs.Show(Arg.Any<ConfirmationDialogViewModel>()).Returns(false);
        GivenUsage(Usage("Class 47", isInstalled: false, _first));
        await _dialog.Activate();
        _dialog.SelectedReplacement = _replacement;
        var isClosed = false;
        _dialog.CloseRequested += _ => isClosed = true;

        await _dialog.ReplaceCommand.ExecuteAsync(null);

        Assert.False(isClosed);
    }

    private void GivenUsage(params RouteVehicleUsage[] usage)
    {
        _routeVehicles.GetVehicleUsage(default!, default).ReturnsForAnyArgs(usage.ToList());
    }

    private static RouteVehicleUsage Usage(string name, bool isInstalled, params Scenario[] scenarios)
    {
        return new RouteVehicleUsage
        {
            Blueprint = TestData.Blueprint($@"RailVehicles\{name.Replace(" ", string.Empty)}.xml"),
            Name = name,
            BlueprintType = BlueprintType.Engine,
            VehicleCount = scenarios.Length,
            Scenarios = scenarios,
            IsInstalled = isInstalled,
        };
    }

    private static RollingStockEntry Stock(string blueprintId)
    {
        return new RollingStockEntry
        {
            Blueprint = TestData.Blueprint(blueprintId),
            LocomotiveName = Path.GetFileNameWithoutExtension(blueprintId.Replace('\\', '/')),
            DisplayName = string.Empty,
            BlueprintType = BlueprintType.Engine,
        };
    }
}
