namespace JsonParserPerf.Protobuf.Deserialization.WellKnown;

// Recent Any type URLs, so a repeated @type skips decoding the URL and the registry lookups.
// Fixed size, and only URLs the registry resolved get in, so untrusted input cannot grow it.
internal sealed class AnyTypeCache
{
    private const int Size = 8;

    private readonly Entry?[] _entries = new Entry?[Size];
    private int _next;

    public bool TryGet(ReadOnlySpan<byte> utf8, out string typeUrl, out IProtobufJsonParser parser)
    {
        foreach (var entry in _entries)
        {
            if (entry is not null && utf8.SequenceEqual(entry.Utf8))
            {
                typeUrl = entry.TypeUrl;
                parser = entry.Parser;
                return true;
            }
        }

        typeUrl = null!;
        parser = null!;
        return false;
    }

    // Racing writers may overwrite each other's slot; every entry is immutable, so readers only ever miss.
    public void Add(ReadOnlySpan<byte> utf8, string typeUrl, IProtobufJsonParser parser)
    {
        var slot = (uint)Interlocked.Increment(ref _next) % Size;
        _entries[slot] = new Entry(utf8.ToArray(), typeUrl, parser);
    }

    private sealed class Entry(byte[] utf8, string typeUrl, IProtobufJsonParser parser)
    {
        public byte[] Utf8 { get; } = utf8;
        public string TypeUrl { get; } = typeUrl;
        public IProtobufJsonParser Parser { get; } = parser;
    }
}
