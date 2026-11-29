using System.Buffers.Binary;
using System.Numerics;

namespace JsonParserPerf.Protobuf.Deserialization;

// UTF-8 name to int in O(1). The hash reads only the length and the first and last 4 bytes, so its cost is fixed.
// All names share one byte array and entries sit in one array, so a lookup touches few cache lines.
internal sealed class Utf8NameTable
{
    private struct Entry
    {
        public int Start;
        public int Length;
        public int Value;

        // Entry index + 1; 0 ends a chain.
        public int Next;
    }

    // Entry index + 1; 0 ends a chain.
    private readonly int[] _buckets;
    private readonly Entry[] _entries;
    private readonly byte[] _bytes;
    private readonly int _mask;

    // Entry i keeps index i. A repeated name keeps its first value.
    public Utf8NameTable(ReadOnlySpan<(byte[] Name, int Value)> entries)
    {
        var size = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(entries.Length * 2, 1));
        _buckets = new int[size];
        _mask = size - 1;
        _entries = new Entry[entries.Length];

        var total = 0;
        foreach (var (name, _) in entries)
        {
            total += name.Length;
        }

        _bytes = new byte[total];

        var start = 0;
        for (var i = 0; i < entries.Length; i++)
        {
            var (name, value) = entries[i];
            name.CopyTo(_bytes, start);
            _entries[i] = new Entry { Start = start, Length = name.Length, Value = value };
            start += name.Length;

            if (TryGetValue(name, out _))
            {
                continue;
            }

            ref var bucket = ref _buckets[Hash(name) & _mask];
            _entries[i].Next = bucket;
            bucket = i + 1;
        }
    }

    public bool TryGetValue(ReadOnlySpan<byte> name, out int value)
    {
        var entries = _entries;
        for (var i = _buckets[Hash(name) & _mask] - 1; (uint)i < (uint)entries.Length; i = entries[i].Next - 1)
        {
            ref var entry = ref entries[i];
            if (entry.Length == name.Length && name.SequenceEqual(_bytes.AsSpan(entry.Start, entry.Length)))
            {
                value = entry.Value;
                return true;
            }
        }

        value = 0;
        return false;
    }

    // Like TryGetValue, but only checks the entry at index, so a caller that can guess the entry skips the hash.
    public bool TryGetValueAt(int index, ReadOnlySpan<byte> name, out int value)
    {
        if ((uint)index < (uint)_entries.Length)
        {
            ref var entry = ref _entries[index];
            if (entry.Length == name.Length && name.SequenceEqual(_bytes.AsSpan(entry.Start, entry.Length)))
            {
                value = entry.Value;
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
