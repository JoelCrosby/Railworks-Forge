using System.Globalization;

using Avalonia.Collections;

namespace RailworksForge.ViewModels;

public sealed class ProductGroupDescription : DataGridGroupDescription
{
    public override object GroupKeyFromItem(object item, int level, CultureInfo culture)
    {
        return item is MissingAssetItem asset ? asset.ProductGroupLabel : string.Empty;
    }
}
