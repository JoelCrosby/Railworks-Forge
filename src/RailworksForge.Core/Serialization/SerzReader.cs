using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace RailworksForge.Core.Serialization;

public enum SerzNodeKind
{
    Open,
    Close,
    Value,
    Array,
    Reference,
    Nil,
    Blob,
}

public sealed class SerzReader
{
    private const string DeltaString = "cDeltaString";
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private readonly byte[] _data;
    private readonly int _length;
    private readonly List<string> _strings = [];
    private readonly Chunk?[] _chunks = new Chunk[255];
    private int _position;
    private int _valueOffset;
    private int _valueCount;
    private string _valueType = string.Empty;
    private string? _value;
    private string[]? _values;
    private int _nextChunk;
    private bool _hasHeader;

    public SerzReader(byte[] data) : this(data, data.Length)
    {
    }

    // Reads only the first length bytes, so a pooled buffer larger than its content can be read in place.
    public SerzReader(byte[] data, int length)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, data.Length);

        _data = data;
        _length = length;
    }

    public SerzNodeKind Kind { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Type { get; private set; } = string.Empty;

    public int Id { get; private set; }

    public string Value => _value ??= FormatScalar();

    public bool IsFloat { get; private set; }

    public double FloatValue => IsFloat ? ReadFloat(_valueType, _data.AsSpan(_valueOffset)) : 0;

    public string[] Values => _values ??= FormatArray();

    public ReadOnlyMemory<byte> Blob { get; private set; }

    public bool Read()
    {

        if (!_hasHeader)
        {
            ReadHeader();
        }

        while (_position < _length)
        {
            var chunk = ReadChunk();

            if (chunk.Kind == 'C')
            {
                ReadBytes(5);
                continue;
            }

            ReadNode(chunk);

            return true;
        }

        return false;
    }

    public InvalidDataException InvalidData(string message)
    {
        return new InvalidDataException($"{message} at SERZ byte offset {_position}.");
    }

    public static string FormatFloat(double value, string format)
    {

        if (double.IsPositiveInfinity(value))
        {
            return "inf";
        }

        if (double.IsNegativeInfinity(value))
        {
            return "-inf";
        }

        // serz64.exe prints NaN with the MSVC runtime, which writes any NaN with its sign bit set as -nan(ind).
        if (double.IsNaN(value))
        {
            return double.IsNegative(value) ? "-nan(ind)" : "nan";
        }

        return value.ToString(format, Invariant).ToLowerInvariant();
    }

    private void ReadHeader()
    {

        if (!ReadBytes(8).SequenceEqual("SERZ\0\0\x01\0"u8))
        {
            throw InvalidData("Unsupported SERZ header");
        }

        _hasHeader = true;
    }

    // Numbers are formatted only when asked for, since most readers want a few strings out of millions of nodes.
    // Strings are always read in order, because each new one is added to the table that later nodes refer to.
    private void ReadNode(Chunk chunk)
    {
        Name = chunk.Name;
        Type = chunk.Type;
        Id = 0;
        IsFloat = false;
        Blob = ReadOnlyMemory<byte>.Empty;
        _value = string.Empty;
        _values = [];
        _valueType = chunk.Type;

        switch (chunk.Kind)
        {
            case 'P':
                Kind = SerzNodeKind.Open;
                Id = BinaryPrimitives.ReadInt32LittleEndian(ReadBytes(4));
                ReadUInt32();
                break;
            case 'p':
                Kind = SerzNodeKind.Close;
                break;
            case 'V':
                Kind = SerzNodeKind.Value;
                IsFloat = chunk.Type is "sFloat32" or "sFloat64";
                ReadScalar(chunk.Type);
                break;
            case 'A':
                Kind = SerzNodeKind.Array;
                ReadArray(chunk.Type);
                break;
            case 'R':
                Kind = SerzNodeKind.Reference;
                _valueType = "sInt32";
                _valueOffset = _position;
                _value = null;
                ReadBytes(4);
                break;
            case 'N':
                Kind = SerzNodeKind.Nil;
                break;
            case 'B':
                Kind = SerzNodeKind.Blob;
                var size = ReadLength();
                var start = _position;
                ReadBytes(size);
                Blob = _data.AsMemory(start, size);
                break;
            default:
                throw InvalidData($"Unsupported chunk '{chunk.Kind}'");
        }
    }

    private void ReadScalar(string type)
    {
        if (type == DeltaString)
        {
            _value = ReadString();

            return;
        }

        _valueOffset = _position;
        _value = IsFloat ? string.Empty : null;
        ReadBytes(GetValueSize(type));
    }

    private void ReadArray(string type)
    {
        var count = ReadByte();

        if (type == DeltaString)
        {
            var strings = new string[count];

            for (var i = 0; i < count; i++)
            {
                strings[i] = ReadString();
            }

            _values = strings;

            return;
        }

        _valueOffset = _position;
        _valueCount = count;
        _values = null;
        ReadBytes(GetValueSize(type) * count);
    }

    private string FormatScalar()
    {
        return FormatValue(_valueType, _data.AsSpan(_valueOffset));
    }

    private string[] FormatArray()
    {
        var size = GetValueSize(_valueType);
        var values = new string[_valueCount];

        for (var i = 0; i < values.Length; i++)
        {
            values[i] = FormatValue(_valueType, _data.AsSpan(_valueOffset + i * size));
        }

        return values;
    }

    private Chunk ReadChunk()
    {
        var index = ReadByte();

        if (index != byte.MaxValue)
        {
            return _chunks[index] ?? throw InvalidData($"Unknown chunk index {index}");
        }

        var kind = (char)ReadByte();
        var hasName = kind is 'P' or 'p' or 'V' or 'A' or 'R';
        var name = hasName ? ReadString() : string.Empty;
        var hasType = kind is 'V' or 'A';
        var type = hasType ? ReadString() : string.Empty;
        var chunk = new Chunk(kind, name, type);
        _chunks[_nextChunk] = chunk;
        _nextChunk = (_nextChunk + 1) % _chunks.Length;

        return chunk;
    }

    private string ReadString()
    {
        var index = BinaryPrimitives.ReadUInt16LittleEndian(ReadBytes(2));

        if (index != ushort.MaxValue)
        {

            if (index >= _strings.Count)
            {
                throw InvalidData($"Unknown string index {index}");
            }

            return _strings[index];
        }

        var count = ReadLength();
        var start = _position;
        var charCount = 0;
        var hasEncodedSurrogates = false;

        // SERZ counts characters rather than UTF-8 bytes, with each CESU-8 surrogate counted as its own character.
        for (var i = 0; i < count; i++)
        {
            var remaining = _data.AsSpan(_position, _length - _position);
            var status = Rune.DecodeFromUtf8(remaining, out var rune, out var consumed);

            if (status == System.Buffers.OperationStatus.Done)
            {
                _position += consumed;
                charCount += rune.Utf16SequenceLength;
                continue;
            }

            if (!IsEncodedSurrogate(remaining))
            {
                throw InvalidData("Invalid or truncated UTF-8 string");
            }

            _position += 3;
            charCount++;
            hasEncodedSurrogates = true;
        }

        var value = hasEncodedSurrogates
            ? DecodeWithSurrogates(_data.AsSpan(start, _position - start), charCount)
            : Encoding.UTF8.GetString(_data, start, _position - start);

        _strings.Add(value);

        return value;
    }

    // Some game text stores characters outside the BMP as two 3-byte UTF-16 surrogates (CESU-8), which strict UTF-8
    // decoding rejects.
    private static bool IsEncodedSurrogate(ReadOnlySpan<byte> bytes)
    {

        if (bytes.Length < 3)
        {
            return false;
        }

        var hasSurrogateLeadByte = bytes[0] == 0xED;
        var hasSurrogateRange = (bytes[1] & 0xE0) == 0xA0;
        var hasContinuationByte = (bytes[2] & 0xC0) == 0x80;

        return hasSurrogateLeadByte && hasSurrogateRange && hasContinuationByte;
    }

    private static string DecodeWithSurrogates(ReadOnlySpan<byte> bytes, int charCount)
    {
        var chars = charCount <= 256 ? stackalloc char[charCount] : new char[charCount];
        var written = 0;

        while (!bytes.IsEmpty)
        {

            if (IsEncodedSurrogate(bytes))
            {
                chars[written++] = (char)(0xD000 | ((bytes[1] & 0x3F) << 6) | (bytes[2] & 0x3F));
                bytes = bytes[3..];
                continue;
            }

            Rune.DecodeFromUtf8(bytes, out var rune, out var consumed);
            written += rune.EncodeToUtf16(chars[written..]);
            bytes = bytes[consumed..];
        }

        return new string(chars);
    }

    private int GetValueSize(string type)
    {
        return type switch
        {
            "bool" or "sInt8" or "sUInt8" => 1,
            "sInt16" or "sUInt16" => 2,
            "sInt32" or "sUInt32" or "sFloat32" => 4,
            "sInt64" or "sUInt64" or "sFloat64" => 8,
            _ => throw InvalidData($"Unsupported value type '{type}'"),
        };
    }

    private static string FormatValue(string type, ReadOnlySpan<byte> bytes)
    {
        return type switch
        {
            "bool" => bytes[0] == 0 ? "0" : "1",
            "sInt8" => unchecked((sbyte)bytes[0]).ToString(Invariant),
            "sUInt8" => bytes[0].ToString(Invariant),
            "sInt16" => BinaryPrimitives.ReadInt16LittleEndian(bytes).ToString(Invariant),
            "sUInt16" => BinaryPrimitives.ReadUInt16LittleEndian(bytes).ToString(Invariant),
            "sInt32" => BinaryPrimitives.ReadInt32LittleEndian(bytes).ToString(Invariant),
            "sUInt32" => BinaryPrimitives.ReadUInt32LittleEndian(bytes).ToString(Invariant),
            "sInt64" => BinaryPrimitives.ReadInt64LittleEndian(bytes).ToString(Invariant),
            "sUInt64" => BinaryPrimitives.ReadUInt64LittleEndian(bytes).ToString(Invariant),
            _ => FormatFloat(ReadFloat(type, bytes), "F7"),
        };
    }

    private static double ReadFloat(string type, ReadOnlySpan<byte> bytes)
    {
        if (type == "sFloat32")
        {
            return BinaryPrimitives.ReadSingleLittleEndian(bytes);
        }

        return BinaryPrimitives.ReadDoubleLittleEndian(bytes);
    }

    private byte ReadByte()
    {
        return ReadBytes(1)[0];
    }

    private uint ReadUInt32()
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(ReadBytes(4));
    }

    private int ReadLength()
    {
        var length = ReadUInt32();

        if (length > _length - _position)
        {
            throw InvalidData("Length exceeds remaining input");
        }

        return (int)length;
    }

    private ReadOnlySpan<byte> ReadBytes(int count)
    {

        if (count > _length - _position)
        {
            throw InvalidData("Unexpected end of input");
        }

        var bytes = _data.AsSpan(_position, count);
        _position += count;

        return bytes;
    }

    private sealed record Chunk(char Kind, string Name, string Type);
}
