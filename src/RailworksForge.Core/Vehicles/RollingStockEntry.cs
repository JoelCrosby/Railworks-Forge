using AngleSharp.Dom;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Common;
using RailworksForge.Core.Content;
using RailworksForge.Core.Extensions;

namespace RailworksForge.Core.Vehicles;

public class RollingStockEntry
{
    public required Blueprint Blueprint { get; init; }

    public required string LocomotiveName { get; init; }

    public required string DisplayName { get; init; }

    public required BlueprintType BlueprintType { get; init; }

    public ContentOrigin Origin { get; init; } = ContentOrigin.None;

    public string Name
    {
        get
        {
            var hasDisplayName = !string.IsNullOrWhiteSpace(DisplayName);
            var hasLocomotiveName = !string.IsNullOrWhiteSpace(LocomotiveName);

            if (hasDisplayName)
            {
                return DisplayName;
            }

            if (hasLocomotiveName)
            {
                return LocomotiveName;
            }

            var normalisedPath = Blueprint.BlueprintId.Replace('\\', '/');

            return Path.GetFileNameWithoutExtension(normalisedPath);
        }
    }

    public static RollingStockEntry Parse(IElement el, Blueprint blueprint)
    {
        var locomotiveName = el.SelectTextContent("Name");
        var displayName = el.SelectLocalisedStringContent("DisplayName");
        var blueprintType = Utilities.ParseBlueprintType(el.FirstElementChild?.NodeName);

        return new RollingStockEntry
        {
            Blueprint = blueprint,
            LocomotiveName = locomotiveName,
            DisplayName = displayName,
            BlueprintType = blueprintType,
        };
    }
}
