using System.Collections.Concurrent;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Exceptions;
using RailworksForge.Core.Scenarios;

using Serilog;

namespace RailworksForge.Core.Vehicles;

public sealed class RouteVehicleService(IScenarioService scenarioService) : IRouteVehicleService
{
    private const int MaxParallelReads = 4;

    public async Task<List<RouteVehicleUsage>> GetVehicleUsage(
        IReadOnlyList<Scenario> scenarios,
        CancellationToken cancellationToken)
    {
        var uses = new ConcurrentBag<(Scenario Scenario, ScenarioRailVehicle Vehicle)>();
        var options = new ParallelOptions
        {
            CancellationToken = cancellationToken,
            MaxDegreeOfParallelism = MaxParallelReads,
        };

        await Parallel.ForEachAsync(scenarios, options, async (scenario, token) =>
        {
            foreach (var vehicle in await ReadVehicles(scenario, token))
            {
                uses.Add((scenario, vehicle));
            }
        });

        return uses
            .GroupBy(use => use.Vehicle.Blueprint, BlueprintComparer.IgnoreCase)
            .Select(ToUsage)
            .OrderBy(usage => usage.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    // Scenarios are saved one at a time, each only once all of its consists are edited, so a cancelled or failed
    // replacement leaves every scenario either fully replaced or untouched.
    public async Task<List<ScenarioVehicleReplacementResult>> ReplaceVehicle(
        RouteVehicleReplacement replacement,
        IProgress<RouteVehicleReplacementProgress> progress,
        CancellationToken cancellationToken)
    {
        var results = new List<ScenarioVehicleReplacementResult>(replacement.Scenarios.Count);

        foreach (var scenario in replacement.Scenarios)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await ReplaceInScenario(scenario, replacement, cancellationToken);

            results.Add(result);
            progress.Report(new RouteVehicleReplacementProgress
            {
                Completed = results.Count,
                Total = replacement.Scenarios.Count,
                Result = result,
            });
        }

        return results;
    }

    // Quick Drive templates have no Scenario.bin, and one saved as XML text can't be edited, so neither has vehicles
    // that could be replaced. A scenario that can't be read is left out rather than hiding every other scenario.
    private static async Task<List<ScenarioRailVehicle>> ReadVehicles(
        Scenario scenario,
        CancellationToken cancellationToken)
    {
        try
        {
            var binary = await scenario.ReadBinary(cancellationToken);
            var isSerz = binary.AsSpan().StartsWith("SERZ"u8);

            return isSerz ? ScenarioRailVehicleReader.Read(binary, cancellationToken) : [];
        }
        catch (FileNotFoundException)
        {
            return [];
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.Warning(exception, "Could not read the vehicles in scenario {Scenario}", scenario.Id);

            return [];
        }
    }

    private static RouteVehicleUsage ToUsage(
        IGrouping<Blueprint,
        (Scenario Scenario, ScenarioRailVehicle Vehicle)> group)
    {
        var first = group.First().Vehicle;
        var name = first.Name;
        var hasName = !string.IsNullOrWhiteSpace(name);
        var scenarios = group.Select(use => use.Scenario).Distinct().OrderBy(scenario => scenario.Name).ToList();

        return new RouteVehicleUsage
        {
            Blueprint = first.Blueprint,
            Name = hasName ? name : Path.GetFileNameWithoutExtension(first.Blueprint.BlueprintId.Replace('\\', '/')),
            BlueprintType = first.BlueprintType,
            VehicleCount = group.Count(),
            Scenarios = scenarios,
            IsInstalled = first.Blueprint.AcquisitionState is AcquisitionState.Found,
        };
    }

    private async Task<ScenarioVehicleReplacementResult> ReplaceInScenario(
        Scenario scenario,
        RouteVehicleReplacement replacement,
        CancellationToken cancellationToken)
    {
        try
        {
            var editor = scenarioService.CreateEditor(scenario);
            var session = await editor.GetSession(cancellationToken);
            var replaced = 0;

            foreach (var consist in session.GetConsists(cancellationToken))
            {
                var targets = session
                    .GetVehicles(consist, cancellationToken)
                    .Where(vehicle => BlueprintComparer.IgnoreCase.Equals(vehicle, replacement.Target))
                    .ToList();

                if (targets.Count == 0)
                {
                    continue;
                }

                await session.ReplaceVehicles(consist, targets, replacement.Replacement);
                replaced += targets.Count;
            }

            var isSaved = replaced == 0 || await editor.Apply(cancellationToken);

            if (!isSaved)
            {
                throw new ScenarioChangedException();
            }

            return new ScenarioVehicleReplacementResult { Scenario = scenario, VehiclesReplaced = replaced };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.Error(
                exception,
                "Could not replace {Blueprint} in scenario {Scenario}",
                replacement.Target.BlueprintId,
                scenario.Id);

            return new ScenarioVehicleReplacementResult { Scenario = scenario, Error = exception.Message };
        }
    }
}
