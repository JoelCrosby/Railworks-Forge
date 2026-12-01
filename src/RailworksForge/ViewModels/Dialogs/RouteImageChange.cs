namespace RailworksForge.ViewModels;

public sealed record RouteImageChange
{
    public static RouteImageChange RestoreOriginal { get; } = new();

    public byte[]? Image { get; init; }
}
