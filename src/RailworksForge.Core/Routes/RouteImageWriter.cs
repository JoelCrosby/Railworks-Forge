using RailworksForge.Core.Common;

namespace RailworksForge.Core.Routes;

// The game shows a loose RouteInformation/Image.png ahead of the one packed in the route's archive, so a new image is
// always written loose. The image the route had before Forge first changed it is kept apart from the dated backups,
// which a later details or track edit would otherwise fill with Forge's own image.
public static class RouteImageWriter
{
    private const string OriginalImageName = "original-image.png";
    private const string NoOriginalImageName = "original-image.none";

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static bool HasReplacedImage(Route route)
    {
        var hasOriginalImage = File.Exists(GetOriginalImagePath(route));
        var hadNoOriginalImage = File.Exists(GetNoOriginalImagePath(route));

        return hasOriginalImage || hadNoOriginalImage;
    }

    public static async Task WriteImage(Route route, byte[] image, CancellationToken cancellationToken = default)
    {
        var isPng = image.AsSpan().StartsWith(PngSignature);

        if (!isPng)
        {
            throw new ArgumentException("route images must be PNG data", nameof(image));
        }

        var needsOriginalRecord = !HasReplacedImage(route);
        var originalImage = needsOriginalRecord ? await ReadLooseImage(route, cancellationToken) : null;

        route.CreateImageBackup();

        await WriteLooseImage(route, image, cancellationToken);

        if (needsOriginalRecord)
        {
            await RecordOriginalImage(route, originalImage, cancellationToken);
        }
    }

    public static async Task RestoreOriginalImage(Route route, CancellationToken cancellationToken = default)
    {
        var originalImagePath = GetOriginalImagePath(route);
        var noOriginalImagePath = GetNoOriginalImagePath(route);

        if (File.Exists(originalImagePath))
        {
            var originalImage = await File.ReadAllBytesAsync(originalImagePath, cancellationToken);

            await WriteLooseImage(route, originalImage, cancellationToken);
            File.Delete(originalImagePath);

            return;
        }

        if (File.Exists(noOriginalImagePath))
        {
            Paths.DeleteFile(route.LooseImagePath);
            File.Delete(noOriginalImagePath);
        }
    }

    private static async Task<byte[]?> ReadLooseImage(Route route, CancellationToken cancellationToken)
    {
        var looseImagePath = route.LooseImagePath;

        return File.Exists(looseImagePath) ? await File.ReadAllBytesAsync(looseImagePath, cancellationToken) : null;
    }

    // Recorded only once the new image is in place, so a save that fails leaves the route looking untouched.
    private static async Task RecordOriginalImage(Route route, byte[]? originalImage, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(route.BackupDirectory);

        if (originalImage is null)
        {
            await File.WriteAllBytesAsync(GetNoOriginalImagePath(route), [], cancellationToken);

            return;
        }

        await File.WriteAllBytesAsync(GetOriginalImagePath(route), originalImage, cancellationToken);
    }

    private static async Task WriteLooseImage(Route route, byte[] image, CancellationToken cancellationToken)
    {
        var destination = route.LooseImagePath;
        var stagingPath = $"{destination}.forge-staging";

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        try
        {
            await File.WriteAllBytesAsync(stagingPath, image, cancellationToken);

            Paths.MoveIntoPlace(stagingPath, destination);
        }
        finally
        {
            File.Delete(stagingPath);
        }
    }

    private static string GetOriginalImagePath(Route route)
    {
        return Path.Join(route.BackupDirectory, OriginalImageName);
    }

    private static string GetNoOriginalImagePath(Route route)
    {
        return Path.Join(route.BackupDirectory, NoOriginalImageName);
    }
}
