using System;
using System.Collections.Generic;
using System.IO;

using RailworksForge.Core.Assets;
using RailworksForge.Core.Content;
using RailworksForge.Core.Routes;
using RailworksForge.Translations;

namespace RailworksForge.ViewModels;

// One per product, shared by its rows. The game treats provider and product names case-insensitively, so rows that
// spell a product differently still belong together.
public sealed class MissingProduct
{
    public required string Provider { get; init; }

    public required string Product { get; init; }

    public required MissingAssetReason Reason { get; init; }

    public required ContentOrigin Origin { get; init; }

    public int MissingCount { get; set; }

    public int VisibleCount { get; set; }
}

public sealed class MissingAssetItem(MissingAsset asset, MissingProduct product)
{
    public MissingAsset Asset { get; } = asset;

    public MissingProduct ProductGroup { get; } = product;

    public string Provider => Asset.Blueprint.BlueprintSetIdProvider;

    public string Product => Asset.Blueprint.BlueprintSetIdProduct;

    public string BlueprintId => Asset.Blueprint.BlueprintId;

    public string ProductName => $@"{Provider}\{Product}";

    public string Name => Path.GetFileNameWithoutExtension(BlueprintId.Replace('\\', '/'));

    public string ExpectedPath => Asset.Blueprint.BinaryPath;

    public string ProductPath => Asset.Blueprint.ProductPath;

    public int RouteFileCount => Asset.RouteFileCount;

    public MissingAssetReason Reason => Asset.Reason;

    public bool IsProductNotInstalled => Reason is MissingAssetReason.ProductNotInstalled;

    public bool IsFileMissing => Reason is MissingAssetReason.FileMissing;

    public string StatusText => GetStatusText(Reason);

    public bool HasSteamPage => ProductGroup.Origin.SteamUrl is not null;

    public string? SteamUrl => ProductGroup.Origin.SteamUrl;

    public string? SteamWebUrl => ProductGroup.Origin.SteamWebUrl;

    public string? SteamAddOnName => ProductGroup.Origin switch
    {
        { SteamAppId: null } => null,
        { Title: {} title } => title,
        { SteamAppId: {} appId } => string.Format(Strings.source_dlc_tooltip.CurrentValue, appId),
    };

    public string ProductGroupLabel => string.Format(
        Strings.missing_asset_group.CurrentValue,
        ProductGroup.Provider,
        ProductGroup.Product,
        ProductGroup.VisibleCount,
        GetStatusText(ProductGroup.Reason));

    public string RouteFileCountText => string.Format(Strings.missing_asset_route_files.CurrentValue, RouteFileCount);

    public string Explanation => IsProductNotInstalled
        ? NotInstalledExplanation
        : Strings.missing_asset_file_missing_hint.CurrentValue;

    private string NotInstalledExplanation
    {
        get
        {
            var explanation = string.Format(
                Strings.missing_asset_not_installed_hint.CurrentValue,
                ProductPath,
                ProductGroup.MissingCount);

            if (SteamAddOnName is not {} addOn)
            {
                return explanation;
            }

            var steamHint = string.Format(Strings.missing_asset_steam_hint.CurrentValue, addOn);

            return $"{explanation} {steamHint}";
        }
    }

    public string SearchIndex { get; } = CreateSearchIndex(asset);

    public static List<MissingAssetItem> CreateAll(IEnumerable<MissingAsset> assets)
    {
        var products = new Dictionary<(string, string), MissingProduct>(ProductId.NameComparer);
        var items = new List<MissingAssetItem>();

        foreach (var asset in assets)
        {
            var blueprint = asset.Blueprint;
            var productKey = (blueprint.BlueprintSetIdProvider, blueprint.BlueprintSetIdProduct);

            if (!products.TryGetValue(productKey, out var product))
            {
                product = new MissingProduct
                {
                    Provider = blueprint.BlueprintSetIdProvider,
                    Product = blueprint.BlueprintSetIdProduct,
                    Reason = asset.Reason,
                    Origin = asset.Origin,
                };

                products[productKey] = product;
            }

            product.MissingCount++;
            product.VisibleCount++;
            items.Add(new MissingAssetItem(asset, product));
        }

        return items;
    }

    public static string GetStatusText(MissingAssetReason reason)
    {
        var label = reason is MissingAssetReason.ProductNotInstalled
            ? Strings.missing_asset_not_installed
            : Strings.missing_asset_file_missing;

        return label.CurrentValue;
    }

    private static string CreateSearchIndex(MissingAsset asset)
    {
        var blueprint = asset.Blueprint;
        var searchText = string.Join(
            ' ',
            blueprint.BlueprintSetIdProvider,
            blueprint.BlueprintSetIdProduct,
            blueprint.BlueprintId);

        return searchText.ToLowerInvariant();
    }
}
