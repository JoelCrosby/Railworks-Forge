using System;
using System.Collections.Generic;
using System.Linq;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Backups;
using RailworksForge.Core.Common;
using RailworksForge.Core.Consists;
using RailworksForge.Core.Content;
using RailworksForge.Core.ContentReports;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Vehicles;
using RailworksForge.Reports;
using RailworksForge.Services;
using RailworksForge.ViewModels;

namespace RailworksForge.DesignData;

public static class DesignViewModels
{
    public static NavigationBarViewModel NavigationBar
    {
        get
        {
            var navigation = (NavigationService)DesignServices.Get<INavigationService>();

            navigation.CurrentRoute = new RouteViewModel(DesignData.Route);
            navigation.CurrentScenario = DesignData.Scenario;

            return DesignServices.Get<NavigationBarViewModel>();
        }
    }

    public static StatusBarViewModel StatusBar
    {
        get
        {
            var statusBar = DesignServices.Create<StatusBarViewModel>();

            statusBar.ScenarioProgress.Status = new ScenarioProgressStatus { State = ScenarioProgressState.Loading };

            return statusBar;
        }
    }

    public static ScenarioProgressViewModel ScenarioProgress
    {
        get
        {
            var progress = DesignServices.Create<ScenarioProgressViewModel>();

            progress.Status = new ScenarioProgressStatus { State = ScenarioProgressState.Failed };

            return progress;
        }
    }

    public static UpdateViewModel Update
    {
        get
        {
            var update = DesignServices.Create<UpdateViewModel>();

            update.Version = "1.2.0";

            return update;
        }
    }

    public static ProgressIndicatorViewModel ProgressIndicator => new()
    {
        IsLoading = true,
        Progress = 34,
        ProgressMessage = "Loading...",
        StatusMessage = "Installing package 2 of 8...",
    };

    public static ChangeRouteImageViewModel ChangeRouteImage
    {
        get
        {
            var route = new RouteViewModel(DesignData.Route);

            return DesignServices.Create<ChangeRouteImageViewModel>(route);
        }
    }

    public static RestoreBackupViewModel RestoreBackup
    {
        get
        {
            var target = new BackupTarget
            {
                Name = DesignData.Scenario.Name,
                BackupDirectory = DesignData.Scenario.BackupDirectory,
                Backups =
                [
                    new BackupArchive
                    {
                        Path = "backup-2026-12-05_09-12-44-1a2b3c.zip",
                        CreatedAt = new DateTimeOffset(2026, 12, 5, 9, 12, 44, TimeSpan.Zero),
                        Reason = BackupReason.ScenarioSave,
                        Files =
                        [
                            "Scenario.bin",
                            "Scenario.bin.MD5",
                            "ScenarioProperties.xml",
                            "ScenarioProperties.xml.MD5",
                        ],
                        Size = 1_843_200,
                    },
                    new BackupArchive
                    {
                        Path = "backup-2026-11-28_18-40-02-4d5e6f.zip",
                        CreatedAt = new DateTimeOffset(2026, 11, 28, 18, 40, 2, TimeSpan.Zero),
                        Reason = BackupReason.Unknown,
                        Files = ["Scenario.bin", "ScenarioProperties.xml"],
                        Size = 1_790_000,
                    },
                ],
            };

            return DesignServices.Create<RestoreBackupViewModel>(target);
        }
    }

    public static ApplyPresetViewModel ApplyPreset
    {
        get
        {
            var viewModel = DesignServices.Create<ApplyPresetViewModel>();
            var rows = new List<PresetViewModel>
            {
                new(DesignPreset("Riviera Express", "Class 47", vehicles: 9, missing: 0)),
                new(DesignPreset("Night Riviera sleepers", "Class 57/6", vehicles: 12, missing: 3)),
            };

            viewModel.Presets.ReplaceWith(rows);
            viewModel.SelectedPreset = rows[0];

            return viewModel;
        }
    }

    public static DuplicateScenarioViewModel DuplicateScenario => new(DesignData.Scenario);

    public static InstallPackagesViewModel InstallPackages
    {
        get
        {
            List<PackagePreview> previews =
            [
                new PackagePreview
                {
                    PackagePath = "Riviera Repaints.rwp",
                    Name = "Riviera Repaints",
                    Author = "GWR Painters",
                    IsAlreadyInstalled = false,
                    FileCount = 214,
                    ReplacedFiles =
                    [
                        @"Assets\Kuju\RailSimulator\RailVehicles\Diesel\Class47\Default\Engine\Class47.bin",
                        @"Assets\Kuju\RailSimulator\RailVehicles\Diesel\Class47\Default\Textures\Class47_body.TgPcDx",
                    ],
                    ReplacedSize = 6_420_000,
                },
                new PackagePreview
                {
                    PackagePath = "Night Riviera Scenarios.rwp",
                    Name = "Night Riviera Scenarios",
                    Author = "Sleeper Works",
                    IsAlreadyInstalled = true,
                    FileCount = 18,
                    ReplacedFiles = [],
                    ReplacedSize = 0,
                },
            ];

            return new InstallPackagesViewModel(previews);
        }
    }

    public static UninstallPackageViewModel UninstallPackage
    {
        get
        {
            var viewModel = DesignServices.Create<UninstallPackageViewModel>();
            var rows = new List<InstalledPackageViewModel>
            {
                new(DesignInstalledPackage("Riviera Repaints", "GWR Painters", files: 214, hasBackup: true)),
                new(DesignInstalledPackage("Night Riviera Scenarios", "Sleeper Works", files: 18, hasBackup: false)),
            };

            viewModel.Packages.Reset(rows);
            viewModel.SelectedPackage = rows[0];

            return viewModel;
        }
    }

    private static InstalledPackage DesignInstalledPackage(string name, string author, int files, bool hasBackup)
    {
        return new InstalledPackage
        {
            Name = name,
            Author = author,
            Files = Enumerable.Range(0, files).Select(index => $@"Assets\{name}\File{index}.bin").ToList(),
            HasInstallBackup = hasBackup,
        };
    }

    private static PresetConsist DesignPreset(string name, string locomotiveName, int vehicles, int missing)
    {
        var blueprint = new Blueprint
        {
            BlueprintSetIdProvider = "DTG",
            BlueprintSetIdProduct = "GWEC",
            BlueprintId = @"RailVehicles\Diesel\Class47\Class47.xml",
        };
        var entries = Enumerable
            .Range(0, vehicles)
            .Select(_ => new ConsistEntry { Blueprint = blueprint, Flipped = false })
            .ToList();
        var preset = new SavedConsist { Name = name, LocomotiveName = locomotiveName, ConsistElement = string.Empty };
        var consist = new PreloadConsist
        {
            LocomotiveName = locomotiveName,
            DisplayName = name,
            Blueprint = blueprint,
            ConsistEntries = entries,
            IsReskin = false,
        };

        return new PresetConsist { Preset = preset, Consist = consist, MissingVehicles = missing };
    }

    public static RouteDetailViewModel RouteDetail
    {
        get
        {
            var route = new RouteViewModel(DesignData.Route);
            var viewModel = DesignServices.Create<RouteDetailViewModel>(route);

            var rows = DesignData.Scenarios.ConvertAll(scenario => new ScenarioRowViewModel(scenario));
            var missing = new ScenarioContentStatus
            {
                ScenarioId = rows[0].Scenario.Id,
                Check = ScenarioContentCheck.Full,
                MissingProducts =
                [
                    new MissingContentProduct(
                        new ProductId { Provider = "JustTrains", Product = "Class20" },
                        ContentOrigin.None),
                ],
            };

            rows[0].ContentStatus = missing;
            viewModel.Scenarios.Reset(rows);
            viewModel.MissingContentCount = 1;

            return viewModel;
        }
    }

    public static ReplaceScenarioVehicleViewModel ReplaceScenarioVehicle
    {
        get
        {
            var scenarios = DesignData.Scenarios;
            var viewModel = DesignServices.Create<ReplaceScenarioVehicleViewModel>(DesignData.Route, scenarios);
            var hopperScenarios = scenarios.Take(4).ToList();
            var vehicles = new List<RouteVehicleItem>
            {
                DesignRouteVehicle(
                    "Class 47",
                    @"RailVehicles\Diesel\Class47\Class47.xml",
                    BlueprintType.Engine,
                    12,
                    scenarios,
                    isInstalled: false),
                DesignRouteVehicle(
                    "HAA Hopper",
                    @"RailVehicles\Freight\HAA\HAA.xml",
                    BlueprintType.Wagon,
                    240,
                    hopperScenarios,
                    isInstalled: true),
            };

            viewModel.Vehicles = vehicles;
            viewModel.SelectedVehicle = vehicles[0];

            return viewModel;
        }
    }

    private static RouteVehicleItem DesignRouteVehicle(
        string name,
        string blueprintId,
        BlueprintType type,
        int count,
        List<Scenario> scenarios,
        bool isInstalled)
    {
        var usage = new RouteVehicleUsage
        {
            Blueprint = new Blueprint
            {
                BlueprintSetIdProvider = "Kuju",
                BlueprintSetIdProduct = "RailSimulator",
                BlueprintId = blueprintId,
            },
            Name = name,
            BlueprintType = type,
            VehicleCount = count,
            Scenarios = scenarios,
            IsInstalled = isInstalled,
        };

        return new RouteVehicleItem(usage);
    }

    public static ScenarioDetailViewModel ScenarioDetail => DesignServices.Create<ScenarioDetailViewModel>(DesignData.Scenario);

    public static SettingsViewModel Settings => DesignServices.Get<SettingsViewModel>();

    public static ConfirmationDialogViewModel ConfirmationDialog => new()
    {
        Title = "Replace Consist",
        BodyText = "Are you sure you want to replace the selected consist(s).",
        AcceptLabel = "Replace Consist",
    };

    public static SaveConsistViewModel SaveConsist => new()
    {
        Name = "Class 390 'Pendolino'",
        LocomotiveName = "Class 390 'Pendolino'",
    };

    public static EditScenarioDetailsViewModel EditScenarioDetails => new(new ScenarioDetails
    {
        Name = LocalisedText.From(
            (GameLanguage.English, "[DWA] IR 1831: Dej Calatori - Beclean pe Somes"),
            (GameLanguage.German, "[DWA] IR 1831: Dej Calatori - Beclean pe Someș")),
        Description = LocalisedText.From((GameLanguage.English, "<supply description>")),
        Briefing = LocalisedText.From((GameLanguage.English, "<supply briefing>")),
        StartLocation = LocalisedText.From((GameLanguage.English, "Dej Calatori")),
        DurationMinutes = 50,
        Rating = 4,
        Season = ScenarioSeason.Summer,
        StartDate = new DateOnly(2010, 7, 1),
        StartTime = new TimeSpan(14, 14, 0),
        ScenarioClass = ScenarioClass.Standard,
    });

    public static EditRouteDetailsViewModel EditRouteDetails => new("fc8df6e1-dc30-4efc-92a6-2fe065b39826", new RouteDetails
    {
        Name = LocalisedText.From((GameLanguage.English, "Tirol Austria"), (GameLanguage.German, "Tirol Österreich")),
        AuthoredLanguage = "en",
        IsLocked = true,
    });

    public static ReplaceConsistViewModel ReplaceConsist => DesignServices.Create<ReplaceConsistViewModel>();

    public static CheckAssetsViewModel CheckAssets
    {
        get
        {
            var viewModel = DesignServices.Create<CheckAssetsViewModel>(DesignData.Route);

            viewModel.Progress.Reset(["Route scenery and track", "Checking which blueprints are installed"]);
            viewModel.Progress.Show(0, 24, 100, "24 of 100 files");

            return viewModel;
        }
    }

    public static ExportAssetReportViewModel ExportAssetReport
    {
        get
        {
            var items = MissingAssetItem.CreateAll(
            [
                DesignMissingAsset(
                    "RSC",
                    "ECMLNorth",
                    @"Scenery\Gantry.xml",
                    MissingAssetReason.ProductNotInstalled) with { Origin = DesignSteamAddOn },
                DesignMissingAsset(
                    "RSC",
                    "ECMLNorth",
                    @"Scenery\Viaduct.xml",
                    MissingAssetReason.ProductNotInstalled) with { Origin = DesignSteamAddOn },
                DesignMissingAsset("AP", "EnhancementPack", @"Scenery\Oak.xml", MissingAssetReason.FileMissing),
            ]);

            var source = new AssetReportSource
            {
                Summary = new AssetReportSummary
                {
                    RouteName = DesignData.Route.Name,
                    CheckedAt = new DateTimeOffset(2026, 12, 1, 14, 32, 0, TimeSpan.Zero),
                    FilesRead = 1284,
                    BlueprintCount = 6912,
                    MissingCount = items.Count,
                },
                All = items,
                Filtered = items,
                Selected = items.Take(1).ToList(),
            };

            return DesignServices.Create<ExportAssetReportViewModel>(source);
        }
    }

    public static ExportContentReportViewModel ExportContentReport
    {
        get
        {
            var target = new ContentReportTarget(DesignData.Route, null);
            var viewModel = DesignServices.Create<ExportContentReportViewModel>(target);

            viewModel.ShowReport(DesignContentReport(ContentReportSubject.Route), includesRouteScenery: true);

            return viewModel;
        }
    }

    public static ExportContentReportViewModel ExportScenarioContentReport
    {
        get
        {
            var target = new ContentReportTarget(DesignData.Route, DesignData.Scenario);
            var viewModel = DesignServices.Create<ExportContentReportViewModel>(target);
            var scenarioReport = DesignContentReport(ContentReportSubject.Scenario);
            var report = scenarioReport with { ScenarioName = DesignData.Scenario.Name };

            viewModel.ShowReport(report, includesRouteScenery: false);

            return viewModel;
        }
    }

    private static ContentReport DesignContentReport(ContentReportSubject subject)
    {
        var routeScenery = new ContentUser(ContentUserKind.RouteScenery, DesignData.Route.Id, DesignData.Route.Name);
        var scenario = new ContentUser(ContentUserKind.Scenario, DesignData.Scenario.Id, DesignData.Scenario.Name);
        var gantry = DesignMissingAsset(
            "RSC",
            "ECMLNorth",
            @"Scenery\Gantry.xml",
            MissingAssetReason.ProductNotInstalled);
        var oak = DesignMissingAsset("AP", "EnhancementPack", @"Scenery\Oak.xml", MissingAssetReason.FileMissing);

        ContentReportProduct[] products =
        [
            new()
            {
                Product = new ProductId { Provider = "RSC", Product = "ECMLNorth" },
                Status = ProductStatus.NotInstalled,
                Origin = DesignSteamAddOn,
                IsBaseGame = false,
                BlueprintCount = 1,
                MissingBlueprints = [gantry.Blueprint],
                UsedBy = [routeScenery],
                UsageByKind = [new ContentKindUsage(ContentUserKind.RouteScenery, 1, [gantry.Blueprint])],
            },
            new()
            {
                Product = new ProductId { Provider = "AP", Product = "EnhancementPack" },
                Status = ProductStatus.PartlyInstalled,
                Origin = ContentOrigin.UnlistedDlc,
                IsBaseGame = false,
                BlueprintCount = 24,
                MissingBlueprints = [oak.Blueprint],
                UsedBy = [routeScenery, scenario],
                UsageByKind =
                [
                    new ContentKindUsage(ContentUserKind.RouteScenery, 20, [oak.Blueprint]),
                    new ContentKindUsage(ContentUserKind.Scenario, 4, []),
                ],
            },
            new()
            {
                Product = new ProductId { Provider = "Kuju", Product = "RailSimulator" },
                Status = ProductStatus.Installed,
                Origin = ContentOrigin.None,
                IsBaseGame = true,
                BlueprintCount = 310,
                MissingBlueprints = [],
                UsedBy = [routeScenery, scenario],
                UsageByKind =
                [
                    new ContentKindUsage(ContentUserKind.RouteScenery, 290, []),
                    new ContentKindUsage(ContentUserKind.Scenario, 20, []),
                ],
            },
        ];

        return new ContentReport
        {
            Subject = subject,
            RouteName = DesignData.Route.Name,
            CreatedAt = new DateTimeOffset(2026, 12, 1, 14, 32, 0, TimeSpan.Zero),
            Duration = TimeSpan.FromSeconds(12),
            RouteFilesRead = 1284,
            ScenariosRead = 1,
            BlueprintCount = 335,
            Products = products,
        };
    }

    private static ContentOrigin DesignSteamAddOn => ContentOrigin.FromDlc(
        new SteamAddOn(222634, "East Coast Main Line North"));

    private static MissingAsset DesignMissingAsset(
        string provider,
        string product,
        string blueprintId,
        MissingAssetReason reason)
    {
        return new MissingAsset
        {
            Blueprint = new Blueprint
            {
                BlueprintSetIdProvider = provider,
                BlueprintSetIdProduct = product,
                BlueprintId = blueprintId,
            },
            Reason = reason,
            RouteFileCount = 3,
        };
    }

    public static ReplaceTrackViewModel ReplaceTrack
    {
        get
        {
            var tracks = new TrackCatalog(DesignServices.Get<ITrackService>());
            var viewModel = DesignServices.Create<ReplaceTrackViewModel>(DesignData.Route);

            viewModel.RouteTracks = TrackBlueprints
                .Select(blueprint => new SelectTrackViewModel(tracks) { RouteBlueprint = blueprint, TrackCount = 512 })
                .ToList();

            return viewModel;
        }
    }

    private static List<Blueprint> TrackBlueprints =>
    [
        CreateTrackBlueprint(@"RailNetwork\Track\HL_Track_Concrete01.xml"),
        CreateTrackBlueprint(@"RailNetwork\Track\HL_Track_Concrete02.xml"),
        CreateTrackBlueprint(@"RailNetwork\Track\HL_Track_ConcreteNW.xml"),
        CreateTrackBlueprint(@"RailNetwork\Track\Inv_Road.xml"),
    ];

    private static Blueprint CreateTrackBlueprint(string blueprintId)
    {
        return new Blueprint
        {
            BlueprintSetIdProvider = "DTG",
            BlueprintSetIdProduct = "HamburgLubeck",
            BlueprintId = blueprintId,
        };
    }
}
