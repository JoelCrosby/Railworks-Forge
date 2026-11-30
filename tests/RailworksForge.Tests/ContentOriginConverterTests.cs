using System.Globalization;

using Echoes;

using RailworksForge.Converters;
using RailworksForge.Core.Content;
using RailworksForge.Tests.Support;

namespace RailworksForge.Tests;

[Collection(GlobalStateCollection.Name)]
public sealed class ContentOriginConverterTests : IDisposable
{
    private readonly CultureInfo _previousCulture = TranslationProvider.Culture;

    public ContentOriginConverterTests()
    {
        TranslationProvider.SetCulture(CultureInfo.GetCultureInfo("en-GB"));
    }

    public void Dispose()
    {
        TranslationProvider.SetCulture(_previousCulture);
    }

    public static TheoryData<ContentOrigin?, string?> Labels => new()
    {
        { ContentOrigin.FromDlc(new SteamAddOn(65255, "Settle to Carlisle")), "DLC · Settle to Carlisle" },
        { ContentOrigin.FromDlc(new SteamAddOn(325981, null)), "DLC" },
        { ContentOrigin.UnlistedDlc, "DLC" },
        { ContentOrigin.FromWorkshop(3001), "Workshop" },
        { ContentOrigin.None, null },
        { null, null },
    };

    public static TheoryData<ContentOrigin?, string?> Tooltips => new()
    {
        { ContentOrigin.FromDlc(new SteamAddOn(65255, "Settle to Carlisle")), "Settle to Carlisle\nSteam DLC, app 65255" },
        { ContentOrigin.FromDlc(new SteamAddOn(325981, null)), "Steam DLC, app 325981" },
        { ContentOrigin.UnlistedDlc, "Dovetail Games content that isn’t in the game’s DLC list" },
        { ContentOrigin.FromWorkshop(3001), "Steam Workshop item 3001" },
        { ContentOrigin.None, null },
    };

    [Theory]
    [MemberData(nameof(Labels))]
    public void ContentOriginConverter_NamesTheSource(ContentOrigin? origin, string? expected)
    {
        var label = ValueConverters.ContentOriginConverter.Convert(origin, typeof(string), null, CultureInfo.InvariantCulture);

        Assert.Equal(expected, label);
    }

    [Theory]
    [MemberData(nameof(Tooltips))]
    public void ContentOriginTooltipConverter_DescribesTheSource(ContentOrigin? origin, string? expected)
    {
        var converter = ValueConverters.ContentOriginTooltipConverter;
        var tooltip = converter.Convert(origin, typeof(string), null, CultureInfo.InvariantCulture);

        Assert.Equal(expected, tooltip);
    }
}
