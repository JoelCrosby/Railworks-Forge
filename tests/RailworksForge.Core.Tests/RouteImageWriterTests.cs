using System.IO.Compression;

using RailworksForge.Core.Packaging;
using RailworksForge.Core.Routes;

namespace RailworksForge.Core.Tests;

public sealed class RouteImageWriterTests : IDisposable
{
    private static readonly byte[] OriginalImage = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 1, 1];
    private static readonly byte[] NewImage = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 2, 2, 2];
    private static readonly byte[] SecondImage = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 3, 3, 3];

    private readonly DirectoryInfo _routeDirectory = Directory.CreateTempSubdirectory("railworks-route-");
    private readonly DirectoryInfo _backupDirectory = Directory.CreateTempSubdirectory("railworks-backups-");
    private readonly RouteService _service = new();
    private readonly Route _route;

    public RouteImageWriterTests()
    {
        _route = new Route
        {
            Id = _routeDirectory.Name,
            Name = "Highland Line",
            RoutePropertiesPath = Path.Join(_routeDirectory.FullName, "RouteProperties.xml"),
            DirectoryPath = _routeDirectory.FullName,
            PackagingType = PackagingType.Unpacked,
            BackupDirectory = _backupDirectory.FullName,
        };
    }

    public void Dispose()
    {
        _routeDirectory.Delete(recursive: true);
        _backupDirectory.Delete(recursive: true);
    }

    [Fact]
    public async Task UpdateImage_CreatesTheRouteInformationFolder()
    {
        await _service.UpdateImage(_route, NewImage);

        var written = File.ReadAllBytes(Path.Join(_routeDirectory.FullName, "RouteInformation", "Image.png"));

        Assert.Equal(NewImage, written);
        Assert.True(_service.HasReplacedImage(_route));
    }

    [Fact]
    public async Task UpdateImage_ReplacesAnImageWhoseNameDiffersInCase()
    {
        var lowercasePath = WriteLooseImage("routeinformation", "image.png", OriginalImage);

        await _service.UpdateImage(_route, NewImage);

        var images = Directory.GetFiles(_routeDirectory.FullName, "*", SearchOption.AllDirectories);
        var image = Assert.Single(images);

        // Windows file names ignore case, so replacing the file there can also change the case of its name.
        Assert.Equal(lowercasePath, image, ignoreCase: OperatingSystem.IsWindows());
        Assert.Equal(NewImage, File.ReadAllBytes(lowercasePath));
    }

    [Fact]
    public async Task UpdateImage_BacksUpOnlyTheImageItReplaces()
    {
        WriteLooseImage("RouteInformation", "Image.png", OriginalImage);
        WriteLooseImage("Networks", "Tracks.bin", new byte[4096]);
        File.WriteAllText(Path.Join(_routeDirectory.FullName, "RouteProperties.xml"), "<cRouteProperties />");

        await _service.UpdateImage(_route, NewImage);

        var backup = Assert.Single(Directory.GetFiles(_route.BackupDirectory, "*.zip"));
        using var archive = ZipFile.OpenRead(backup);
        var entry = Assert.Single(archive.Entries);

        Assert.Equal("RouteInformation/Image.png", entry.FullName);
    }

    [Fact]
    public async Task UpdateImage_RejectsDataThatIsNotPng()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0];

        await Assert.ThrowsAsync<ArgumentException>(() => _service.UpdateImage(_route, jpeg));

        Assert.False(_service.HasReplacedImage(_route));
    }

    [Fact]
    public async Task RestoreOriginalImage_PutsBackTheFirstImageAfterSeveralChanges()
    {
        var imagePath = WriteLooseImage("RouteInformation", "Image.png", OriginalImage);

        await _service.UpdateImage(_route, NewImage);
        await _service.UpdateImage(_route, SecondImage);
        await _service.RestoreOriginalImage(_route);

        Assert.Equal(OriginalImage, File.ReadAllBytes(imagePath));
        Assert.False(_service.HasReplacedImage(_route));
    }

    [Fact]
    public async Task RestoreOriginalImage_RemovesTheLooseImageWhenTheRouteHadNone()
    {
        await _service.UpdateImage(_route, NewImage);
        await _service.RestoreOriginalImage(_route);

        var imagePath = Path.Join(_routeDirectory.FullName, "RouteInformation", "Image.png");

        Assert.False(File.Exists(imagePath));
        Assert.False(_service.HasReplacedImage(_route));
    }

    [Fact]
    public async Task UpdateImage_FailedWrite_LeavesTheRouteLookingUntouched()
    {
        var blockedImagePath = Directory.CreateDirectory(Path.Join(_routeDirectory.FullName, "RouteInformation", "Image.png"));

        var error = await Record.ExceptionAsync(() => _service.UpdateImage(_route, NewImage));

        // Linux reports writing over a folder as an IOException; Windows reports it as access denied.
        var isWriteFailure = error is IOException or UnauthorizedAccessException;
        var leftovers = Directory.GetFiles(blockedImagePath.Parent!.FullName);

        Assert.True(isWriteFailure, $"Expected a failed write, but got {error?.GetType().Name ?? "no exception"}");
        Assert.False(_service.HasReplacedImage(_route));
        Assert.Empty(leftovers);
    }

    [Fact]
    public async Task UpdateImage_WhenTheOriginalCantBeRecorded_LeavesTheImageAlone()
    {
        var imagePath = WriteLooseImage("RouteInformation", "Image.png", OriginalImage);
        Directory.CreateDirectory(Path.Join(_route.BackupDirectory, "original-image.png"));

        var error = await Record.ExceptionAsync(() => _service.UpdateImage(_route, NewImage));

        Assert.True(error is IOException or UnauthorizedAccessException, $"Expected a failed record, got {error}");
        Assert.Equal(OriginalImage, File.ReadAllBytes(imagePath));
    }

    [Fact]
    public void HasReplacedImage_IsFalseForAnUntouchedRoute()
    {
        WriteLooseImage("RouteInformation", "Image.png", OriginalImage);

        Assert.False(_service.HasReplacedImage(_route));
    }

    private string WriteLooseImage(string folderName, string fileName, byte[] content)
    {
        var folder = Directory.CreateDirectory(Path.Join(_routeDirectory.FullName, folderName));
        var path = Path.Join(folder.FullName, fileName);

        File.WriteAllBytes(path, content);

        return path;
    }
}
