using System.Buffers.Binary;
using System.Text;

namespace RailworksForge.Core.Tests;

internal sealed class SerzBuilder
{
    private readonly List<byte> _bytes = [.. "SERZ\0\0\x01\0"u8];

    public SerzBuilder Scenario(string id, uint score, string completion, byte medals)
    {
        return Open("sSDScenario")
            .Open("ScenarioID").Open("cGUID").String("DevString", id).Close("cGUID").Close("ScenarioID")
            .UInt32("Score", score)
            .String("Completion", completion)
            .Open("QuickDriveInfo").UInt32("Score", 999).Close("QuickDriveInfo")
            .UInt8("MedalsAwarded", medals)
            .Close("sSDScenario");
    }

    public SerzBuilder Open(string name)
    {
        Chunk('P', name);
        Int32(0);
        Int32(0);

        return this;
    }

    public SerzBuilder Close(string name)
    {
        Chunk('p', name);

        return this;
    }

    public SerzBuilder String(string name, string value)
    {
        Chunk('V', name, "cDeltaString");
        Text(value);

        return this;
    }

    public SerzBuilder UInt32(string name, uint value)
    {
        Chunk('V', name, "sUInt32");
        Int32((int)value);

        return this;
    }

    public SerzBuilder UInt8(string name, byte value)
    {
        Chunk('V', name, "sUInt8");
        _bytes.Add(value);

        return this;
    }

    public byte[] Build()
    {
        return [.. _bytes];
    }

    private void Chunk(char kind, string name, string? type = null)
    {
        _bytes.Add(byte.MaxValue);
        _bytes.Add((byte)kind);
        Text(name);

        if (type is not null)
        {
            Text(type);
        }
    }

    private void Text(string value)
    {
        _bytes.AddRange([byte.MaxValue, byte.MaxValue]);
        Int32(value.Length);
        _bytes.AddRange(Encoding.UTF8.GetBytes(value));
    }

    private void Int32(int value)
    {
        var buffer = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        _bytes.AddRange(buffer);
    }
}
