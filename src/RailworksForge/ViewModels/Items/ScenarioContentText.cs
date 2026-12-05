using System.Collections.Generic;
using System.Linq;
using System.Text;

using RailworksForge.Core.Content;
using RailworksForge.Core.Scenarios;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

public static class ScenarioContentText
{
    private const int MaxListedItems = 8;

    public static string? Describe(ScenarioContentStatus? status)
    {
        if (status is null)
        {
            return null;
        }

        if (status.Error is {} error)
        {
            return string.Format(Strings.content_check_failed.CurrentValue, error);
        }

        if (!status.HasMissingContent)
        {
            return null;
        }

        var text = new StringBuilder();
        var products = status.MissingProducts.Select(DescribeProduct).ToList();
        var blueprints = status.MissingBlueprints.Select(blueprint => blueprint.BlueprintId).ToList();

        AppendSection(text, Strings.content_not_installed.CurrentValue, products);
        AppendSection(text, Strings.content_files_missing.CurrentValue, blueprints);

        // Only the full check reads every vehicle, so a quick result may not be the whole list.
        if (status.Check is ScenarioContentCheck.Required)
        {
            text.AppendLine().Append(Strings.content_check_required_note.CurrentValue);
        }

        return text.ToString().TrimEnd();
    }

    private static string DescribeProduct(MissingContentProduct product)
    {
        var name = product.Product.ToString();
        var addOn = product.Origin is { Source: ContentSource.Dlc, Title: {} title } ? title : null;

        return addOn is null ? name : string.Format(Strings.content_product_with_add_on.CurrentValue, name, addOn);
    }

    private static void AppendSection(StringBuilder text, string heading, List<string> items)
    {
        if (items.Count == 0)
        {
            return;
        }

        text.AppendLine(heading);

        foreach (var item in items.Take(MaxListedItems))
        {
            text.Append("  ").AppendLine(item);
        }

        var hiddenCount = items.Count - MaxListedItems;

        if (hiddenCount > 0)
        {
            text.Append("  ").AppendLine(string.Format(Strings.and_more.CurrentValue, hiddenCount));
        }

        text.AppendLine();
    }
}
