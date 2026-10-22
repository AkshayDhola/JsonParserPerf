using System.Buffers.Binary;
using System.Numerics;

namespace JsonParserPerf.Protobuf.Deserialization;

// UTF-8 name to int in O(1). The hash reads only the length and the first and last 4 bytes, so its cost is fixed.
internal sealed class Utf8NameTable
{
    // Entry index + 1; 0 ends a chain.
    private readonly int[] _buckets;
    private readonly int[] _next;
    private readonly byte[][] _names;
    private readonly int[] _values;
    private readonly int _mask;

    // A repeated name keeps its first value.
    public Utf8NameTable(ReadOnlySpan<(byte[] Name, int Value)> entries)
    {
        var size = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(entries.Length * 2, 1));
        _buckets = new int[size];
        _mask = size - 1;
        _next = new int[entries.Length];
        _names = new byte[entries.Length][];
        _values = new int[entries.Length];

        var count = 0;
        foreach (var (name, value) in entries)
        {
            if (TryGetValue(name, out _))
            {
                continue;
            }

            ref var bucket = ref _buckets[Hash(name) & _mask];
            _names[count] = name;
            _values[count] = value;
            _next[count] = bucket;
            bucket = ++count;
        }
    }

    public bool TryGetValue(ReadOnlySpan<byte> name, out int value)
    {
        for (var i = _buckets[Hash(name) & _mask] - 1; i >= 0; i = _next[i] - 1)
        {
            if (name.SequenceEqual(_names[i]))
            {
                value = _values[i];
                return true;
            }
        }

        value = 0;
        return false;
    }

    private static uint Hash(ReadOnlySpan<byte> name)
    {
        var h = (uint)name.Length * 0x9E3779B1;
        if (name.Length >= 4)
        {
            h ^= BinaryPrimitives.ReadUInt32LittleEndian(name);
            h = BitOperations.RotateLeft(h, 13) * 0x85EBCA6B;
            h ^= BinaryPrimitives.ReadUInt32LittleEndian(name[^4..]);
        }
        else if (name.Length > 0)
        {
            h ^= name[0] | (uint)name[name.Length / 2] << 8 | (uint)name[^1] << 16;
        }

        h *= 0x85EBCA6B;
        return h ^ h >> 15;
    }
}
