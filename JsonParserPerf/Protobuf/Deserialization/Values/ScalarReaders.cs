using System.Buffers;
using System.Buffers.Text;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Google.Protobuf;
using JsonParserPerf.Options;

namespace JsonParserPerf.Protobuf.Deserialization.Values;

internal struct Int32Reader : IValueReader<int>
{
    public static int Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        if (!JsonToken.TryReadInt32(reader, out int value))
        {
            throw JsonToken.InvalidValue("int32");
        }

        return value;
    }
}

internal struct Int64Reader : IValueReader<long>
{
    public static long Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        if (!JsonToken.TryReadInt64(reader, out long value))
        {
            throw JsonToken.InvalidValue("int64");
        }

        return value;
    }
}

internal struct UInt32Reader : IValueReader<uint>
{
    public static uint Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        if (!JsonToken.TryReadUInt32(reader, out uint value))
        {
            throw JsonToken.InvalidValue("uint32");
        }

        return value;
    }
}

internal struct UInt64Reader : IValueReader<ulong>
{
    public static ulong Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        if (!JsonToken.TryReadUInt64(reader, out ulong value))
        {
            throw JsonToken.InvalidValue("uint64");
        }

        return value;
    }
}

internal struct DoubleReader : IValueReader<double>
{
    public static double Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        if (!JsonToken.TryReadDouble(reader, out var value))
        {
            throw JsonToken.InvalidValue("double");
        }

        return value;
    }
}

internal struct FloatReader : IValueReader<float>
{
    public static float Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        if (!JsonToken.TryReadDouble(reader, out var value))
        {
            throw JsonToken.InvalidValue("float");
        }

        var result = (float)value;

        // A finite double too large for a float is out of range, not infinity.
        if (float.IsInfinity(result) && !double.IsInfinity(value))
        {
            throw JsonToken.InvalidValue("float");
        }

        return result;
    }
}

internal struct BoolReader : IValueReader<bool>
{
    public static bool Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        return reader.TokenType switch
        {
            JsonTokenType.True => true,
            JsonTokenType.False => false,
            _ => throw JsonToken.InvalidValue("bool"),
        };
    }
}

internal struct Utf8StringReader : IValueReader<string>
{
    public static JsonTokenType Token => JsonTokenType.String;

    public static string Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        return ReadText(ref reader, options);
    }

    public static string ReadText(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        if (!JsonToken.TryGetRawBytes(reader, out var utf8))
        {
            return DecodeEscaped(ref reader);
        }

        return Decode(ref reader, utf8);
    }

    private static string Decode(ref Utf8JsonReader reader, scoped ReadOnlySpan<byte> utf8)
    {
        if (Ascii.IsValid(utf8))
        {
            return Encoding.Latin1.GetString(utf8);
        }

        // GetString throws on malformed UTF-8, where Encoding.UTF8 would substitute U+FFFD.
        return reader.GetString()!;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string DecodeEscaped(ref Utf8JsonReader reader)
    {
        // Unescaping never grows the value, so the raw length is enough. CopyString checks the UTF-8 it writes.
        var length = JsonToken.RawLength(reader);
        byte[]? rented = null;
        var buffer = length <= JsonToken.MaxStackBytes
            ? stackalloc byte[JsonToken.MaxStackBytes]
            : rented = ArrayPool<byte>.Shared.Rent(length);

        var value = JsonToken.DecodeUtf8(buffer[..reader.CopyString(buffer)]);

        if (rented is not null)
        {
            ArrayPool<byte>.Shared.Return(rented);
        }

        return value;
    }
}

internal struct BytesReader : IValueReader<ByteString>
{
    public static JsonTokenType Token => JsonTokenType.String;

    public static ByteString Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        var raw = JsonToken.TryGetRawBytes(reader, out var base64);
        if (raw && base64.IsEmpty)
        {
            return ByteString.Empty;
        }

        // The array is freshly allocated and never shared, so wrapping it without a copy is safe.
        if (raw && TryDecodeExact(base64, out var exact))
        {
            return UnsafeByteOperations.UnsafeWrap(exact);
        }

        // Escaped, whitespace, or invalid input: the reader's decoder gives the same result and errors as before.
        if (!reader.TryGetBytesFromBase64(out var decoded))
        {
            throw new JsonException("Value is not valid base64 for a bytes field.");
        }

        return UnsafeByteOperations.UnsafeWrap(decoded);
    }

    // Decodes padded base64 straight into an exact-size array, skipping the reader's scratch buffer and copy.
    private static bool TryDecodeExact(ReadOnlySpan<byte> base64, out byte[] bytes)
    {
        bytes = null!;
        if (base64.Length % 4 != 0)
        {
            return false;
        }

        var padding = base64[^1] != (byte)'=' ? 0 : base64[^2] != (byte)'=' ? 1 : 2;
        var length = (base64.Length / 4 * 3) - padding;
        var buffer = new byte[length];

        if (Base64.DecodeFromUtf8(base64, buffer, out var consumed, out var written) != OperationStatus.Done
            || consumed != base64.Length || written != length)
        {
            return false;
        }

        bytes = buffer;
        return true;
    }
}
