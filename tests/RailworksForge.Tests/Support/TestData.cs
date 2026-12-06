using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Consists;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;
using RailworksForge.Core.Scenarios;
using RailworksForge.Core.Vehicles;

namespace RailworksForge.Tests.Support;

public static class TestData
{
    public static Route Route(string name = "West Coast Main Line")
    {
        return new Route
        {
            Id = name,
            Name = name,
            RoutePropertiesPath = $"/routes/{name}/RouteProperties.xml",
            DirectoryPath = $"/routes/{name}",
            PackagingType = PackagingType.Unpacked,
        };
    }

    public static Scenario Scenario(string name = "1A01 Euston - Glasgow")
    {
        return DesignData.DesignData.Scenario with
        {
            Id = name,
            Name = name,
            SearchIndex = name.ToLowerInvariant(),
        };
    }

    public static ScenarioDetails ScenarioDetails()
    {
        return new ScenarioDetails
        {
            Name = LocalisedText.From((GameLanguage.English, "1A01 Euston - Glasgow"), (GameLanguage.German, "1A01 Euston – Glasgow")),
            Description = LocalisedText.From((GameLanguage.English, "<supply description>")),
            Briefing = LocalisedText.From((GameLanguage.English, "Depart on time.")),
            StartLocation = LocalisedText.From((GameLanguage.English, "Euston")),
            DurationMinutes = 50,
            Rating = 4,
            Season = ScenarioSeason.Summer,
            StartDate = new DateOnly(2010, 7, 1),
            StartTime = new TimeSpan(14, 14, 0),
            ScenarioClass = ScenarioClass.Standard,
        };
    }

    public static ScenarioPlayerInfo PlayerInfo(int score)
    {
        return new ScenarioPlayerInfo
        {
            ScenarioId = "scenario",
            Score = score,
            Completion = "Success",
            MedalsAwarded = 1,
        };
    }

    public static Blueprint Blueprint(string blueprintId = @"RailVehicles\Class390.xml")
    {
        return Blueprint("DTG", "WCML", blueprintId);
    }

    public static Blueprint Blueprint(string provider, string product, string blueprintId)
    {
        return new Blueprint
        {
            BlueprintSetIdProvider = provider,
            BlueprintSetIdProduct = product,
            BlueprintId = blueprintId,
        };
    }

    public static MissingAsset MissingAsset(
        string blueprintId = @"Scenery\Missing.xml",
        MissingAssetReason reason = MissingAssetReason.ProductNotInstalled,
        string provider = "DTG",
        string product = "WCML")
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
            RouteFileCount = 2,
        };
    }

    public static RouteAssetCheckResult AssetCheckResult(params MissingAsset[] missing)
    {
        return new RouteAssetCheckResult
        {
            CheckedAt = new DateTimeOffset(2026, 12, 1, 14, 32, 0, TimeSpan.Zero),
            Duration = TimeSpan.FromSeconds(41),
            FilesRead = 120,
            BlueprintCount = 900,
            Missing = missing.ToList(),
        };
    }

    public static Consist Consist(
        string serviceName = "1A01",
        AcquisitionState state = AcquisitionState.Found,
        bool isPlayer = false)
    {
        return new Consist
        {
            Id = serviceName,
            LocomotiveName = "Class 390",
            ServiceName = serviceName,
            ServiceId = serviceName,
            SearchIndex = serviceName.ToLowerInvariant(),
            Vehicles = [],
            ConsistAcquisitionState = state,
            PlayerDriver = isPlayer,
            BlueprintSetIdProvider = "DTG",
            BlueprintSetIdProduct = "WCML",
            BlueprintId = @"RailVehicles\Class390.xml",
        };
    }

    public static ConsistRailVehicle RailVehicle(string id = "1")
    {
        return new ConsistRailVehicle
        {
            Id = id,
            LocomotiveName = "Class 390",
            EntityID = id,
            SearchIndex = id,
            BlueprintSetIdProvider = "DTG",
            BlueprintSetIdProduct = "WCML",
            BlueprintId = @"RailVehicles\Class390\DMRF.xml",
        };
    }

    public static RollingStockEntry RollingStock(string name = "Class 390 DMRF")
    {
        return new RollingStockEntry
        {
            Blueprint = Blueprint($@"RailVehicles\{name}.xml"),
            LocomotiveName = name,
            DisplayName = name,
            BlueprintType = BlueprintType.Engine,
        };
    }

    public static PreloadConsist PreloadConsist(string name = "Class 390 9-car")
    {
        return new PreloadConsist
        {
            LocomotiveName = name,
            DisplayName = name,
            ConsistEntries = [],
            Blueprint = Blueprint($@"PreLoad\{name}.xml"),
            IsReskin = false,
        };
    }

    public static BrowserDirectory ProductDirectory(string name = "WCML")
    {
        var product = new ProductDirectory
        {
            Name = name,
            Path = $"/assets/DTG/{name}",
            ContainsRailVehicles = true,
            ContainsPreloadData = true,
        };

        return new BrowserDirectory(product, _ => true, Fakes.ContentOrigins());
    }

    public static BrowserDirectory ProviderDirectory(string name = "DTG")
    {
        var provider = new ProviderDirectory
        {
            Name = name,
            Path = $"/assets/{name}",
            Products = [],
        };

        return new BrowserDirectory(provider, _ => true, Fakes.ContentOrigins());
    }

    public static Track Track(string name = "Concrete Sleepers")
    {
        return new Track
        {
            Name = name,
            Blueprint = Blueprint($@"RailNetwork\Track\{name}.xml"),
        };
    }

    public static VehicleSearchResult SearchResult(int total, params RollingStockEntry[] vehicles)
    {
        return new VehicleSearchResult([.. vehicles], total);
    }
}
