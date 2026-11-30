using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using System.IO.Hashing;
using System.Text;

using Microsoft.Win32.SafeHandles;

namespace RailworksForge.Core.Assets;

internal enum ZipEntryReadResult
{
    Found,
    Missing,
    Unsupported,
}

// ZipArchive reads every entry in an archive, allocating an object and a name for each, before one can be looked up,
// and route archives hold thousands. This scans the central directory as raw bytes for the one name wanted and reads
// only that entry. Archives it doesn't handle (Zip64, multiple disks, encryption, compression other than deflate)
// report Unsupported, for the caller to read with ZipArchive instead. So does an entry failing its checksum, which
// ZipArchive then reports as corrupt.
internal static class ZipEntryReader
{
    private const uint EndOfCentralDirectorySignature = 0x06054B50;
    private const uint CentralHeaderSignature = 0x02014B50;
    private const uint LocalHeaderSignature = 0x04034B50;
    private const int EndOfCentralDirectoryLength = 22;
    private const int CentralHeaderLength = 46;
    private const int LocalHeaderLength = 30;
    private const int MaxNameLength = ushort.MaxValue;
    private const ushort StoredMethod = 0;
    private const ushort DeflateMethod = 8;
    private const ushort EncryptedFlag = 1;
    private const uint Zip64Marker = uint.MaxValue;

    private static ReadOnlySpan<byte> EndOfCentralDirectoryBytes => [0x50, 0x4B, 0x05, 0x06];

    public static ZipEntryReadResult Read(string archivePath, string entryName, out byte[]? content)
    {
        content = null;

        var isAsciiName = Ascii.IsValid(entryName);
        var fitsInAnEntry = entryName.Length <= MaxNameLength;

        if (!isAsciiName || !fitsInAnEntry)
        {
            return ZipEntryReadResult.Unsupported;
        }

        using var handle = File.OpenHandle(archivePath, options: FileOptions.RandomAccess);

        if (FindCentralDirectory(handle) is not {} directory)
        {
            return ZipEntryReadResult.Unsupported;
        }

        var result = FindEntry(handle, directory, entryName, out var entry);

        if (result is not ZipEntryReadResult.Found)
        {
            return result;
        }

        return ReadContent(handle, entry, out content);
    }

    private static CentralDirectory? FindCentralDirectory(SafeFileHandle handle)
    {
        var fileLength = RandomAccess.GetLength(handle);
        var tailLength = (int)Math.Min(fileLength, EndOfCentralDirectoryLength + ushort.MaxValue);
        var tail = ArrayPool<byte>.Shared.Rent(tailLength);

        try
        {
            var tailSpan = tail.AsSpan(0, tailLength);

            ReadExactly(handle, tailSpan, fileLength - tailLength);

            return ParseEndOfCentralDirectory(tailSpan, fileLength);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(tail);
        }
    }

    // The record ends the file, followed only by a comment, so the last signature whose comment reaches the end is it.
    private static CentralDirectory? ParseEndOfCentralDirectory(ReadOnlySpan<byte> tail, long fileLength)
    {
        var searchEnd = tail.Length - EndOfCentralDirectoryLength + EndOfCentralDirectoryBytes.Length;

        while (searchEnd > 0)
        {
            var start = tail[..searchEnd].LastIndexOf(EndOfCentralDirectoryBytes);

            if (start < 0)
            {
                return null;
            }

            var record = tail[start..];
            var commentLength = BinaryPrimitives.ReadUInt16LittleEndian(record[20..]);
            var endsTheFile = start + EndOfCentralDirectoryLength + commentLength == tail.Length;

            if (endsTheFile)
            {
                return ToCentralDirectory(record, fileLength);
            }

            searchEnd = start + EndOfCentralDirectoryBytes.Length - 1;
        }

        return null;
    }

    private static CentralDirectory? ToCentralDirectory(ReadOnlySpan<byte> record, long fileLength)
    {
        var diskNumber = BinaryPrimitives.ReadUInt16LittleEndian(record[4..]);
        var directoryDisk = BinaryPrimitives.ReadUInt16LittleEndian(record[6..]);
        var entryCount = BinaryPrimitives.ReadUInt16LittleEndian(record[10..]);
        var size = BinaryPrimitives.ReadUInt32LittleEndian(record[12..]);
        var offset = BinaryPrimitives.ReadUInt32LittleEndian(record[16..]);

        var isMultiDisk = diskNumber is not 0 || directoryDisk is not 0;
        var isZip64 = entryCount is ushort.MaxValue || size is Zip64Marker || offset is Zip64Marker;
        var isOutsideFile = offset + (long)size > fileLength || size > Array.MaxLength;

        if (isMultiDisk || isZip64 || isOutsideFile)
        {
            return null;
        }

        return new CentralDirectory(offset, (int)size);
    }

    private static ZipEntryReadResult FindEntry(
        SafeFileHandle handle,
        CentralDirectory directory,
        string entryName,
        out LocatedEntry entry)
    {
        entry = default;

        var buffer = ArrayPool<byte>.Shared.Rent(directory.Size + entryName.Length);

        try
        {
            var headers = buffer.AsSpan(0, directory.Size);
            var name = buffer.AsSpan(directory.Size, entryName.Length);

            ReadExactly(handle, headers, directory.Offset);
            Ascii.FromUtf16(entryName, name, out _);

            return FindEntry(headers, name, out entry);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    // The first entry with the name wins, as with ZipArchive.Entries.FirstOrDefault.
    private static ZipEntryReadResult FindEntry(
        ReadOnlySpan<byte> headers,
        ReadOnlySpan<byte> name,
        out LocatedEntry entry)
    {
        entry = default;

        var position = 0;

        while (position + CentralHeaderLength <= headers.Length)
        {
            var header = headers[position..];

            if (BinaryPrimitives.ReadUInt32LittleEndian(header) != CentralHeaderSignature)
            {
                return ZipEntryReadResult.Unsupported;
            }

            var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(header[28..]);
            var extraLength = BinaryPrimitives.ReadUInt16LittleEndian(header[30..]);
            var commentLength = BinaryPrimitives.ReadUInt16LittleEndian(header[32..]);
            var headerLength = CentralHeaderLength + nameLength + extraLength + commentLength;

            if (CentralHeaderLength + nameLength > header.Length)
            {
                return ZipEntryReadResult.Unsupported;
            }

            var entryNameBytes = header.Slice(CentralHeaderLength, nameLength);

            if (Ascii.EqualsIgnoreCase(entryNameBytes, name))
            {
                return ToLocatedEntry(header, out entry);
            }

            position += headerLength;
        }

        return ZipEntryReadResult.Missing;
    }

    private static ZipEntryReadResult ToLocatedEntry(ReadOnlySpan<byte> header, out LocatedEntry entry)
    {
        var flags = BinaryPrimitives.ReadUInt16LittleEndian(header[8..]);
        var method = BinaryPrimitives.ReadUInt16LittleEndian(header[10..]);
        var checksum = BinaryPrimitives.ReadUInt32LittleEndian(header[16..]);
        var compressedSize = BinaryPrimitives.ReadUInt32LittleEndian(header[20..]);
        var uncompressedSize = BinaryPrimitives.ReadUInt32LittleEndian(header[24..]);
        var localHeaderOffset = BinaryPrimitives.ReadUInt32LittleEndian(header[42..]);

        entry = new LocatedEntry
        {
            Method = method,
            Checksum = checksum,
            LocalHeaderOffset = localHeaderOffset,
            CompressedSize = (int)compressedSize,
            UncompressedSize = (int)uncompressedSize,
        };

        var isEncrypted = (flags & EncryptedFlag) is not 0;
        var hasZip64Size = compressedSize is Zip64Marker || uncompressedSize is Zip64Marker;
        var isZip64 = hasZip64Size || localHeaderOffset is Zip64Marker;
        var isTooLarge = compressedSize > Array.MaxLength || uncompressedSize > Array.MaxLength;
        var isSupportedMethod = method is StoredMethod or DeflateMethod;

        var isSupported = !isEncrypted && !isZip64 && !isTooLarge && isSupportedMethod;

        return isSupported ? ZipEntryReadResult.Found : ZipEntryReadResult.Unsupported;
    }

    private static ZipEntryReadResult ReadContent(SafeFileHandle handle, LocatedEntry entry, out byte[]? content)
    {
        content = null;

        Span<byte> localHeader = stackalloc byte[LocalHeaderLength];

        ReadExactly(handle, localHeader, entry.LocalHeaderOffset);

        if (BinaryPrimitives.ReadUInt32LittleEndian(localHeader) != LocalHeaderSignature)
        {
            return ZipEntryReadResult.Unsupported;
        }

        var nameLength = BinaryPrimitives.ReadUInt16LittleEndian(localHeader[26..]);
        var extraLength = BinaryPrimitives.ReadUInt16LittleEndian(localHeader[28..]);
        var dataOffset = entry.LocalHeaderOffset + LocalHeaderLength + nameLength + extraLength;

        var data = entry.Method is StoredMethod
            ? ReadStored(handle, entry, dataOffset)
            : ReadDeflated(handle, entry, dataOffset);
        var isIntact = Crc32.HashToUInt32(data) == entry.Checksum;

        if (!isIntact)
        {
            return ZipEntryReadResult.Unsupported;
        }

        content = data;

        return ZipEntryReadResult.Found;
    }

    private static byte[] ReadStored(SafeFileHandle handle, LocatedEntry entry, long dataOffset)
    {
        var content = new byte[entry.UncompressedSize];

        ReadExactly(handle, content, dataOffset);

        return content;
    }

    private static byte[] ReadDeflated(SafeFileHandle handle, LocatedEntry entry, long dataOffset)
    {
        var compressed = ArrayPool<byte>.Shared.Rent(entry.CompressedSize);

        try
        {
            ReadExactly(handle, compressed.AsSpan(0, entry.CompressedSize), dataOffset);

            using var compressedStream = new MemoryStream(compressed, 0, entry.CompressedSize, writable: false);
            using var inflater = new DeflateStream(compressedStream, CompressionMode.Decompress);
            var content = new byte[entry.UncompressedSize];

            inflater.ReadExactly(content);

            return content;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(compressed);
        }
    }

    private static void ReadExactly(SafeFileHandle handle, Span<byte> buffer, long fileOffset)
    {
        while (!buffer.IsEmpty)
        {
            var read = RandomAccess.Read(handle, buffer, fileOffset);

            if (read is 0)
            {
                throw new EndOfStreamException("zip archive ended before an entry it lists");
            }

            buffer = buffer[read..];
            fileOffset += read;
        }
    }

    private readonly record struct CentralDirectory(long Offset, int Size);

    private readonly record struct LocatedEntry
    {
        public ushort Method { get; init; }

        public uint Checksum { get; init; }

        public long LocalHeaderOffset { get; init; }

        public int CompressedSize { get; init; }

        public int UncompressedSize { get; init; }
    }
}
