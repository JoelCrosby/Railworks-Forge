using System.IO.Compression;
using System.Text;

namespace RailworksForge.Core.Packaging;

// An .rwp starts with the author's name and a protection flag before the zip data; an .rpk is a zip whose entry
// names start with one extra character.
internal sealed class PackageArchive : IAsyncDisposable
{
    private const string DefaultAuthor = "RailSimulator";

    private readonly FileStream _file;
    private readonly OffsetReadStream _archiveStream;

    private PackageArchive(
        FileStream file,
        OffsetReadStream archiveStream,
        ZipArchive archive,
        string author,
        Protection protection,
        int entryNameIndex)
    {
        _file = file;
        _archiveStream = archiveStream;
        Archive = archive;
        Author = author;
        Protection = protection;
        EntryNameIndex = entryNameIndex;
    }

    public ZipArchive Archive { get; }

    public string Author { get; }

    public Protection Protection { get; }

    public int EntryNameIndex { get; }

    public static async Task<PackageArchive> Open(string filename, CancellationToken cancellationToken)
    {
        var file = File.OpenRead(filename);

        try
        {
            var isRwp = Path.GetExtension(filename).Equals(".rwp", StringComparison.OrdinalIgnoreCase);
            var header = isRwp ? await ReadRwpHeader(file, Path.GetFileName(filename), cancellationToken) : null;
            var archiveStream = new OffsetReadStream(file, file.Position);
            var archive = new ZipArchive(archiveStream, ZipArchiveMode.Read);
            var author = header?.Author ?? DefaultAuthor;
            var protection = header?.Protection ?? Protection.Unprotected;
            var entryNameIndex = isRwp ? 0 : 1;

            return new PackageArchive(file, archiveStream, archive, author, protection, entryNameIndex);
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        Archive.Dispose();
        await _archiveStream.DisposeAsync();
        await _file.DisposeAsync();
    }

    private sealed record RwpHeader(string Author, Protection Protection);

    private static async Task<RwpHeader> ReadRwpHeader(
        Stream stream,
        string packageName,
        CancellationToken cancellationToken)
    {
        var authorLength = stream.ReadByte();

        try
        {
            var isTruncated = authorLength < 0;

            if (isTruncated)
            {
                throw new EndOfStreamException();
            }

            var authorBytes = new byte[authorLength];

            await stream.ReadExactlyAsync(authorBytes, cancellationToken);

            var protection = stream.ReadByte();

            if (protection < 0)
            {
                throw new EndOfStreamException();
            }

            return new RwpHeader(Encoding.UTF8.GetString(authorBytes), (Protection)protection);
        }
        catch (EndOfStreamException exception)
        {
            throw new InvalidDataException(
                $"{packageName} is empty or truncated, so it is not a valid package.",
                exception);
        }
    }
}
