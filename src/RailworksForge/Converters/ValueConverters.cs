using System;

using Avalonia.Data.Converters;

using LucideAvalonia.Enum;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;
using RailworksForge.Core.Packaging;
using RailworksForge.Core.Scenarios;
using RailworksForge.Translations;
using RailworksForge.ViewModels;

namespace RailworksForge.Converters;

public static class ValueConverters
{
    private const int MaximumRating = 5;

    public static FuncValueConverter<int, string> DurationConverter { get; } = new (minutes =>
    {
        var hours = minutes / 60;
        var remainingMinutes = minutes % 60;

        return (hours, remainingMinutes) switch
        {
            (0, 0) => "–",
            (0, _) => string.Format(Strings.duration_minutes_short.CurrentValue, remainingMinutes),
            (_, 0) => string.Format(Strings.duration_hours.CurrentValue, hours),
            _ => string.Format(Strings.duration_hours_minutes.CurrentValue, hours, remainingMinutes),
        };
    });

    public static FuncValueConverter<int, string> RatingConverter { get; } = new (rating =>
    {
        var filled = Math.Clamp(rating, 0, MaximumRating);
        var empty = MaximumRating - filled;

        return new string('●', filled) + new string('○', empty);
    });

    public static FuncValueConverter<ScenarioClass, string> ScenarioClassConverter { get; } = new (value =>
    {
        var label = value switch
        {
            ScenarioClass.Standard => Strings.scenario_class_standard,
            ScenarioClass.FreeRoam => Strings.scenario_class_free_roam,
            ScenarioClass.Career => Strings.scenario_class_career,
            ScenarioClass.Template => Strings.scenario_class_template,
            ScenarioClass.Timetable => Strings.scenario_class_timetable,
            _ => Strings.scenario_class_unknown,
        };

        return label.CurrentValue;
    });

    public static FuncValueConverter<ContentOrigin?, string?> ContentOriginConverter { get; } = new (origin =>
    {
        return origin?.Source switch
        {
            ContentSource.Dlc when origin.Title is {} title => NamedDlcLabel(title),
            ContentSource.Dlc => Strings.source_dlc.CurrentValue,
            ContentSource.Workshop => Strings.source_workshop.CurrentValue,
            _ => null,
        };
    });

    public static FuncValueConverter<ContentOrigin?, string?> ContentOriginTooltipConverter { get; } = new (origin =>
    {
        return origin?.Source switch
        {
            ContentSource.Dlc when origin.Title is {} title => title + "\n" + DlcTooltip(origin),
            ContentSource.Dlc => DlcTooltip(origin),
            ContentSource.Workshop => string.Format(Strings.source_workshop_tooltip.CurrentValue, origin.WorkshopId),
            _ => null,
        };
    });

    public static FuncValueConverter<PackagingType, string> PackagingTypeConverter { get; } = new (value =>
    {
        var label = value is PackagingType.Packed ? Strings.packaging_packed : Strings.unpacked;

        return label.CurrentValue;
    });

    // Seasons arrive as the English names Core parses from the scenario file, and the season icons match on them.
    public static FuncValueConverter<string?, string> SeasonConverter { get; } = new (value =>
    {
        var label = value switch
        {
            "Spring" => Strings.season_spring,
            "Summer" => Strings.season_summer,
            "Autumn" => Strings.season_autumn,
            "Winter" => Strings.season_winter,
            _ => null,
        };

        return label?.CurrentValue ?? value ?? string.Empty;
    });

    // One icon per cell, switched by value: each Lucide control builds its own copy of the icon dictionary, so
    // stacking a hidden icon per possible value multiplied that cost for every row.
    public static FuncValueConverter<ScenarioClass, LucideIconNames> ScenarioClassIconConverter { get; } = new (value =>
    {
        return value switch
        {
            ScenarioClass.Standard => LucideIconNames.Flag,
            ScenarioClass.FreeRoam => LucideIconNames.MapPinned,
            ScenarioClass.Career => LucideIconNames.Trophy,
            ScenarioClass.Timetable => LucideIconNames.CalendarClock,
            ScenarioClass.Template => LucideIconNames.LayoutTemplate,
            _ => LucideIconNames.CircleQuestionMark,
        };
    });

    public static FuncValueConverter<ScenarioResult, LucideIconNames> ScenarioResultIconConverter { get; } = new (value =>
    {
        return value is ScenarioResult.Failed ? LucideIconNames.CircleX : LucideIconNames.CircleCheckBig;
    });

    public static FuncValueConverter<ScenarioResult, string?> ScenarioResultConverter { get; } = new (value =>
    {
        var label = value switch
        {
            ScenarioResult.Completed => Strings.completed,
            ScenarioResult.Failed => Strings.scenario_failed,
            _ => null,
        };

        return label?.CurrentValue;
    });

    public static FuncValueConverter<ScenarioContentStatus?, string?> ScenarioContentTooltipConverter { get; } =
        new (ScenarioContentText.Describe);

    public static FuncValueConverter<ScenarioMedal, string?> ScenarioMedalConverter { get; } = new (value =>
    {
        var label = value switch
        {
            ScenarioMedal.Bronze => Strings.medal_bronze,
            ScenarioMedal.Silver => Strings.medal_silver,
            ScenarioMedal.Gold => Strings.medal_gold,
            _ => null,
        };

        return label?.CurrentValue;
    });

    public static FuncValueConverter<string?, LucideIconNames> SeasonIconConverter { get; } = new (value =>
    {
        return value switch
        {
            "Spring" => LucideIconNames.Flower2,
            "Summer" => LucideIconNames.SunMedium,
            "Autumn" => LucideIconNames.Leaf,
            "Winter" => LucideIconNames.Snowflake,
            _ => LucideIconNames.CircleQuestionMark,
        };
    });

    public static FuncValueConverter<AcquisitionState, LucideIconNames> AcquisitionStateIconConverter { get; } = new (value =>
    {
        return value switch
        {
            AcquisitionState.Found => LucideIconNames.CircleCheck,
            AcquisitionState.Partial => LucideIconNames.TriangleAlert,
            AcquisitionState.Missing => LucideIconNames.CircleX,
            _ => LucideIconNames.CircleQuestionMark,
        };
    });

    public static FuncValueConverter<BlueprintType, string> VehicleTypeConverter { get; } = new (value =>
    {
        var label = value switch
        {
            BlueprintType.Engine => Strings.vehicle_type_engine.CurrentValue,
            BlueprintType.Wagon => Strings.vehicle_type_wagon.CurrentValue,
            BlueprintType.Tender => Strings.vehicle_type_tender.CurrentValue,
            _ => value.ToString(),
        };

        return label;
    });

    public static FuncValueConverter<BlueprintType, LucideIconNames> VehicleTypeIconConverter { get; } = new (value =>
    {
        return value switch
        {
            BlueprintType.Engine => LucideIconNames.TrainFront,
            BlueprintType.Wagon => LucideIconNames.Boxes,
            BlueprintType.Tender => LucideIconNames.Fuel,
            _ => LucideIconNames.CircleQuestionMark,
        };
    });

    public static FuncValueConverter<AcquisitionState, string> AcquisitionStateTooltipConverter { get; } = new (value =>
    {
        var label = value switch
        {
            AcquisitionState.Found => Strings.assets_found,
            AcquisitionState.Partial => Strings.assets_partial,
            AcquisitionState.Missing => Strings.assets_missing,
            _ => Strings.assets_unknown,
        };

        return label.CurrentValue;
    });

    private static string NamedDlcLabel(string title)
    {
        return string.Format(Strings.source_dlc_named.CurrentValue, title);
    }

    private static string DlcTooltip(ContentOrigin origin)
    {
        var isListed = origin.SteamAppId is not null;

        return isListed
            ? string.Format(Strings.source_dlc_tooltip.CurrentValue, origin.SteamAppId)
            : Strings.source_dlc_unlisted_tooltip.CurrentValue;
    }
}
