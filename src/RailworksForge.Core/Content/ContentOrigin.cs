namespace RailworksForge.Core.Content;

public sealed record ContentOrigin
{
    public static ContentOrigin None { get; } = new() { Source = ContentSource.None };

    public static ContentOrigin UnlistedDlc { get; } = new() { Source = ContentSource.Dlc };

    public required ContentSource Source { get; init; }

    public int? SteamAppId { get; init; }

    public string? Title { get; init; }

    public ulong? WorkshopId { get; init; }

    public string? SteamUrl => Source switch
    {
        ContentSource.Dlc when SteamAppId is not null => $"steam://store/{SteamAppId}",
        ContentSource.Workshop => $"steam://url/CommunityFilePage/{WorkshopId}",
        _ => null,
    };

    public string? SteamWebUrl => Source switch
    {
        ContentSource.Dlc when SteamAppId is not null => $"https://store.steampowered.com/app/{SteamAppId}/",
        ContentSource.Workshop => $"https://steamcommunity.com/sharedfiles/filedetails/?id={WorkshopId}",
        _ => null,
    };

    public static ContentOrigin FromDlc(SteamAddOn addOn)
    {
        return new ContentOrigin
        {
            Source = ContentSource.Dlc,
            SteamAppId = addOn.AppId,
            Title = addOn.Title,
        };
    }

    public static ContentOrigin FromWorkshop(ulong workshopId)
    {
        return new ContentOrigin
        {
            Source = ContentSource.Workshop,
            WorkshopId = workshopId,
        };
    }
}
