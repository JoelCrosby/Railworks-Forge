using System.Collections.Generic;
using System.Threading.Tasks;

using RailworksForge.Core.Scenarios;

using RailworksForge.ViewModels;

namespace RailworksForge.Services;

public interface IRouteActionsService
{
    Task<bool> EditDetails(RouteViewModel route, LoadingOperation loading);

    Task ChangeImage(RouteViewModel route, LoadingOperation loading);

    Task ReplaceTrack(RouteViewModel route, LoadingOperation loading);

    Task<VehicleReplacementOutcome?> ReplaceVehicle(RouteViewModel route, IReadOnlyList<Scenario> scenarios, LoadingOperation loading);

    Task CheckAssets(RouteViewModel route);

    Task<bool> RestoreBackup(RouteViewModel route, LoadingOperation loading);
}

// Null from ReplaceVehicle when nothing was replaced; failures are described for the page to show once it reloads.
public sealed record VehicleReplacementOutcome(int ChangedScenarios, string? FailureText);
