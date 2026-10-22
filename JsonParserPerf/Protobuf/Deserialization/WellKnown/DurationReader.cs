using System.Runtime.CompilerServices;
using System.Text.Json;
using Google.Protobuf.WellKnownTypes;
using JsonParserPerf.Options;
using JsonParserPerf.Protobuf.Deserialization.Values;

namespace JsonParserPerf.Protobuf.Deserialization.WellKnown;

internal struct DurationReader : IValueReader<Duration>
{
    private const long MaxSeconds = 315_576_000_000L;

    public static JsonTokenType Token => JsonTokenType.String;

    public static Duration Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        return JsonToken.TryGetRawBytes(reader, out var utf8) ? Parse(utf8) : ReadEscaped(ref reader);
    }

    // Kept apart so the scratch is not zeroed for every unescaped value.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Duration ReadEscaped(ref Utf8JsonReader reader)
    {
        return Parse(JsonToken.UnescapedUtf8(reader, stackalloc byte[JsonToken.MaxStackBytes]));
    }

    private static Duration Parse(ReadOnlySpan<byte> utf8)
    {
        var negative = utf8.StartsWith("-"u8);
        var body = utf8;
        if (negative)
        {
            body = utf8[1..];
        }

        var nanos = 0;

        if (!body.EndsWith("s"u8))
        {
            throw Invalid();
        }

        body = body[..^1];
        var dot = body.IndexOf((byte)'.');
        var whole = body;
        if (dot >= 0)
        {
            whole = body[..dot];
        }

        if (!JsonToken.TryParseDigits(whole, MaxSeconds, out var digits)
            || (dot >= 0 && !TryParseNanos(body[(dot + 1)..], out nanos))
            || ((long)digits == MaxSeconds && nanos != 0))
        {
            throw Invalid();
        }

        var seconds = (long)digits;

        if (negative)
        {
            seconds = -seconds;
            nanos = -nanos;
        }

        return new Duration { Seconds = seconds, Nanos = nanos };
    }

    internal static bool TryParseNanos(ReadOnlySpan<byte> digits, out int nanos)
    {
        if (digits.Length > 9 || !JsonToken.TryParseDigits(digits, 999_999_999, out var value))
        {
            nanos = 0;
            return false;
        }

        nanos = (int)value;

        for (var i = digits.Length; i < 9; i++)
        {
            nanos *= 10;
        }

        return true;
    }

    private static JsonException Invalid()
    {
        return new JsonException("Value is not a protobuf duration of the form \"1.5s\" within ±10000 years.");
    }
}
