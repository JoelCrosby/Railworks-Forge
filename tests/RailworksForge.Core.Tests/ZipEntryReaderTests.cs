using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

using RailworksForge.Core.Assets;

namespace RailworksForge.Core.Tests;

public sealed class ZipEntryReaderTests : IDisposable
{
    private static readonly byte[] Properties = Encoding.UTF8.GetBytes("<cRouteProperties>Tirol</cRouteProperties>");
    private static readonly byte[] Image = Enumerable.Range(0, 5000).Select(index => (byte)(index % 7)).ToArray();

    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("railworks-zip-");

    public void Dispose()
    {
        _directory.Delete(recursive: true);
    }

    [Fact]
    public void Read_ReturnsAStoredEntry()
    {
        var archive = CreateArchive(("RouteProperties.xml", Properties, CompressionLevel.NoCompression));

        var result = ZipEntryReader.Read(archive, "RouteProperties.xml", out var content);

        Assert.Equal(ZipEntryReadResult.Found, result);
        Assert.Equal(Properties, content);
    }

    [Fact]
    public void Read_InflatesADeflatedEntry()
    {
        var archive = CreateArchive(("RouteInformation/Image.png", Image, CompressionLevel.Optimal));

        var result = ZipEntryReader.Read(archive, "RouteInformation/Image.png", out var content);

        Assert.Equal(ZipEntryReadResult.Found, result);
        Assert.Equal(Image, content);
    }

    [Fact]
    public void Read_MatchesTheNameIgnoringCase()
    {
        var archive = CreateArchive(("RouteInformation/Image.png", Image, CompressionLevel.NoCompression));

        var result = ZipEntryReader.Read(archive, "routeinformation/image.PNG", out var content);

        Assert.Equal(ZipEntryReadResult.Found, result);
        Assert.Equal(Image, content);
    }

    [Fact]
    public void Read_ReportsAMissingEntry()
    {
        var archive = CreateArchive(("RouteProperties.xml", Properties, CompressionLevel.NoCompression));

        var result = ZipEntryReader.Read(archive, "Scenarios/ScenarioProperties.xml", out var content);

        Assert.Equal(ZipEntryReadResult.Missing, result);
        Assert.Null(content);
    }

    [Fact]
    public void Read_ReturnsTheFirstOfTwoEntriesWithTheName()
    {
        var archive = CreateArchive(
            ("RouteProperties.xml", Properties, CompressionLevel.NoCompression),
            ("RouteProperties.xml", Image, CompressionLevel.NoCompression));

        ZipEntryReader.Read(archive, "RouteProperties.xml", out var content);

        Assert.Equal(Properties, content);
    }

    [Fact]
    public void Read_ReturnsAnEmptyEntry()
    {
        var archive = CreateArchive(("Empty.txt", [], CompressionLevel.Optimal));

        var result = ZipEntryReader.Read(archive, "Empty.txt", out var content);

        Assert.Equal(ZipEntryReadResult.Found, result);
        Assert.Empty(content!);
    }

    [Fact]
    public void Read_FindsTheDirectoryPastACommentContainingItsSignature()
    {
        var archive = CreateArchive(
            "comment with PK\u0005\u0006 inside",
            ("RouteProperties.xml", Properties, CompressionLevel.NoCompression));

        var result = ZipEntryReader.Read(archive, "RouteProperties.xml", out var content);

        Assert.Equal(ZipEntryReadResult.Found, result);
        Assert.Equal(Properties, content);
    }

    [Fact]
    public void Read_LeavesNonAsciiNamesToZipArchive()
    {
        var archive = CreateArchive(("Zürich.xml", Properties, CompressionLevel.NoCompression));

        var result = ZipEntryReader.Read(archive, "Zürich.xml", out _);

        Assert.Equal(ZipEntryReadResult.Unsupported, result);
        Assert.Equal(Properties, Archives.ReadFileBytes(archive, "Zürich.xml"));
    }

    [Fact]
    public void Read_LeavesACorruptedEntryToZipArchiveToReport()
    {
        var archive = CreateArchive(("RouteProperties.xml", Properties, CompressionLevel.NoCompression));
        var bytes = File.ReadAllBytes(archive);
        var contentStart = bytes.AsSpan().IndexOf(Properties);

        bytes[contentStart] ^= 0xFF;
        File.WriteAllBytes(archive, bytes);

        var result = ZipEntryReader.Read(archive, "RouteProperties.xml", out var content);

        Assert.Equal(ZipEntryReadResult.Unsupported, result);
        Assert.Null(content);
        Assert.Throws<InvalidDataException>(() => Archives.GetTextFileContentFromPath(archive, "RouteProperties.xml"));
    }

    [Fact]
    public void Read_LeavesAnUnsupportedCompressionMethodToZipArchive()
    {
        const ushort bzip2Method = 12;
        var archive = CreateArchive(("RouteProperties.xml", Properties, CompressionLevel.NoCompression));
        var bytes = File.ReadAllBytes(archive);
        var localHeader = bytes.AsSpan().IndexOf("PK\u0003\u0004"u8);
        var centralHeader = bytes.AsSpan().IndexOf("PK\u0001\u0002"u8);

        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(localHeader + 8), bzip2Method);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(centralHeader + 10), bzip2Method);
        File.WriteAllBytes(archive, bytes);

        var result = ZipEntryReader.Read(archive, "RouteProperties.xml", out var content);

        Assert.Equal(ZipEntryReadResult.Unsupported, result);
        Assert.Null(content);
    }

    [Fact]
    public void Read_ReportsAFileThatIsNotAnArchiveAsUnsupported()
    {
        var path = Path.Join(_directory.FullName, "not-a-zip.ap");
        File.WriteAllText(path, "plain text");

        var result = ZipEntryReader.Read(path, "RouteProperties.xml", out _);

        Assert.Equal(ZipEntryReadResult.Unsupported, result);
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    [InlineData("utf-32")]
    public void GetTextFileContentFromPath_DecodesByByteOrderMark(string encodingName)
    {
        var encoding = Encoding.GetEncoding(encodingName);
        var bytes = encoding.GetPreamble().Concat(encoding.GetBytes("Zürich")).ToArray();
        var archive = CreateArchive(("RouteProperties.xml", bytes, CompressionLevel.Optimal));

        var text = Archives.GetTextFileContentFromPath(archive, "/RouteProperties.xml");

        Assert.Equal("Zürich", text);
    }

    [Fact]
    public void GetTextFileContentFromPath_ReadsUtf8WithoutAByteOrderMark()
    {
        var archive = CreateArchive(("RouteProperties.xml", Encoding.UTF8.GetBytes("Zürich"), CompressionLevel.Optimal));

        var text = Archives.GetTextFileContentFromPath(archive, "RouteProperties.xml");

        Assert.Equal("Zürich", text);
    }

    private string CreateArchive(params (string Name, byte[] Content, CompressionLevel Level)[] entries)
    {
        return CreateArchive(null, entries);
    }

    private string CreateArchive(string? comment, params (string Name, byte[] Content, CompressionLevel Level)[] entries)
    {
        var path = Path.Join(_directory.FullName, $"{Guid.NewGuid():N}.ap");

        using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            foreach (var (name, content, level) in entries)
            {
                using var stream = archive.CreateEntry(name, level).Open();

                stream.Write(content);
            }

            if (comment is not null)
            {
                archive.Comment = comment;
            }
        }

        return path;
    }
}
