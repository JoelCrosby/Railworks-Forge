using System.Collections.Generic;

using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

// Warns before an edit removes vehicles that driver instructions target, which would leave those instructions
// pointing at vehicles that no longer exist.
public static class OrphanedTargetsConfirmation
{
    public static ConfirmationDialogViewModel Create(IReadOnlyList<string> vehicleNumbers)
    {
        return new ConfirmationDialogViewModel
        {
            Title = Strings.orphaned_targets_title.CurrentValue,
            BodyText = Warning(vehicleNumbers),
            AcceptLabel = Strings.continue_anyway.CurrentValue,
        };
    }

    // Appended to a confirmation the edit already asks for, so it is only asked once.
    public static string Describe(IReadOnlyList<string> vehicleNumbers)
    {
        return vehicleNumbers.Count is 0 ? string.Empty : $"\n\n{Warning(vehicleNumbers)}";
    }

    private static string Warning(IReadOnlyList<string> vehicleNumbers)
    {
        return string.Format(Strings.orphaned_targets_warning.CurrentValue, string.Join(", ", vehicleNumbers));
    }
}
