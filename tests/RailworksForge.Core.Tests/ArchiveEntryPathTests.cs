using System.IO.Compression;

using RailworksForge.Core.Assets;

namespace RailworksForge.Core.Tests;

public class ArchiveEntryPathTests : IDisposable
{
    private static readonly string ProductDirectory = Path.Join("Assets", "3DTrains", "SceneryPacks");

    private readonly DirectoryInfo _product = Directory.CreateTempSubdirectory("railworks-product-");

    public void Dispose()
    {
        _product.Delete(recursive: true);
    }

    [Fact]
    public void FindProductEntry_FindsArchiveRelativeEntryInNestedArchive()
    {
        var archive = CreateArchive("Scenery/Vegitation/RascalSceneryAssets.ap", "Rural_Deciduous010b3.bin");

        var entryPath = Archives.FindProductEntry(_product.FullName, archive, @"Scenery\Vegitation\Rural_Deciduous010b3.bin");

        Assert.Equal("Rural_Deciduous010b3.bin", entryPath);
    }

    [Fact]
    public void FindProductEntry_FindsProductRelativeEntryInNestedArchive()
    {
        var archive = CreateArchive("Scenery/Trees/Pack.ap", "Scenery/Trees/Oak.bin");

        var entryPath = Archives.FindProductEntry(_product.FullName, archive, @"Scenery\Trees\Oak.bin");

        Assert.Equal("Scenery/Trees/Oak.bin", entryPath);
    }

    [Fact]
    public void FindProductEntry_FindsEntryInRootArchive()
    {
        var archive = CreateArchive("Pack.ap", "Scenery/Trees/Oak.bin");

        var entryPath = Archives.FindProductEntry(_product.FullName, archive, @"scenery\TREES\Oak.bin");

        Assert.Equal("scenery/TREES/Oak.bin", entryPath);
    }

    [Fact]
    public void FindProductEntry_ReturnsNullWhenArchiveLacksEntry()
    {
        var archive = CreateArchive("Scenery/Trees/Pack.ap", "Birch.bin");

        Assert.Null(Archives.FindProductEntry(_product.FullName, archive, @"Scenery\Trees\Oak.bin"));
    }

    private string CreateArchive(string relativeArchivePath, string entryName)
    {
        var archivePath = Path.Join(_product.FullName, relativeArchivePath);

        Directory.CreateDirectory(Path.GetDirectoryName(archivePath)!);

        using var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create);
        archive.CreateEntry(entryName);

        return archivePath;
    }

    [Fact]
    public void GetEntryPath_KeepsPathForArchiveInProductRoot()
    {
        var archive = Path.Join(ProductDirectory, "Pack.ap");

        var entryPath = Archives.GetEntryPath(ProductDirectory, archive, @"Scenery\Trees\Oak.bin");

        Assert.Equal("Scenery/Trees/Oak.bin", entryPath);
    }

    [Theory]
    [InlineData(@"Scenery\Vegitation\Rural_Deciduous010b3.bin")]
    [InlineData("scenery/VEGITATION/Rural_Deciduous010b3.bin")]
    public void GetEntryPath_StripsNestedArchiveFolder(string productRelativePath)
    {
        var archive = Path.Join(ProductDirectory, "Scenery", "Vegitation", "RascalSceneryAssets.ap");

        var entryPath = Archives.GetEntryPath(ProductDirectory, archive, productRelativePath);

        Assert.Equal("Rural_Deciduous010b3.bin", entryPath);
    }

    [Fact]
    public void GetEntryPath_KeepsSubfoldersBelowArchiveFolder()
    {
        var archive = Path.Join(ProductDirectory, "Scenery", "Pack.ap");

        var entryPath = Archives.GetEntryPath(ProductDirectory, archive, @"Scenery\Trees\Oak.bin");

        Assert.Equal("Trees/Oak.bin", entryPath);
    }

    [Theory]
    [InlineData(@"Scenery\Buildings\House.bin")]
    [InlineData(@"Scenery\VegitationExtra\Oak.bin")]
    public void GetEntryPath_ReturnsNullOutsideArchiveFolder(string productRelativePath)
    {
        var archive = Path.Join(ProductDirectory, "Scenery", "Vegitation", "Pack.ap");

        Assert.Null(Archives.GetEntryPath(ProductDirectory, archive, productRelativePath));
    }
}
