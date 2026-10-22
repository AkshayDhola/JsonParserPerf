using System.Runtime.CompilerServices;
using System.Text.Json;
using Google.Protobuf.WellKnownTypes;
using JsonParserPerf.Options;
using JsonParserPerf.Protobuf.Deserialization.Values;

namespace JsonParserPerf.Protobuf.Deserialization.WellKnown;

internal struct TimestampReader : IValueReader<Timestamp>
{
    private const long MinSeconds = -62_135_596_800L;

    private const long MaxSeconds = 253_402_300_799L;

    // DateOnly(1970, 1, 1).DayNumber
    private const int UnixEpochDay = 719_162;

    public static JsonTokenType Token => JsonTokenType.String;

    public static Timestamp Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        return JsonToken.TryGetRawBytes(reader, out var utf8) ? Parse(utf8) : ReadEscaped(ref reader);
    }

    // Kept apart so the scratch is not zeroed for every unescaped value.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Timestamp ReadEscaped(ref Utf8JsonReader reader)
    {
        return Parse(JsonToken.UnescapedUtf8(reader, stackalloc byte[JsonToken.MaxStackBytes]));
    }

    private static Timestamp Parse(ReadOnlySpan<byte> utf8)
    {
        if (!TryParse(utf8, out var seconds, out var nanos))
        {
            throw new JsonException("Value is not an RFC 3339 timestamp in the range 0001-01-01 to 9999-12-31.");
        }

        return new Timestamp { Seconds = seconds, Nanos = nanos };
    }

    private static bool TryParse(ReadOnlySpan<byte> utf8, out long seconds, out int nanos)
    {
        seconds = 0;
        nanos = 0;

        // yyyy-MM-ddTHH:mm:ss, then optional fraction and the offset.
        if (utf8.Length < 20
            || utf8[4] != (byte)'-' || utf8[7] != (byte)'-' || utf8[10] != (byte)'T'
            || utf8[13] != (byte)':' || utf8[16] != (byte)':'
            || !JsonToken.TryParseDigits(utf8[..4], 9999, out var year) || year == 0
            || !JsonToken.TryParseDigits(utf8.Slice(5, 2), 12, out var month) || month == 0
            || !JsonToken.TryParseDigits(utf8.Slice(8, 2), 31, out var day) || day == 0
            || day > (ulong)DateTime.DaysInMonth((int)year, (int)month)
            || !JsonToken.TryParseDigits(utf8.Slice(11, 2), 23, out var hour)
            || !JsonToken.TryParseDigits(utf8.Slice(14, 2), 59, out var minute)
            || !JsonToken.TryParseDigits(utf8.Slice(17, 2), 59, out var second))
        {
            return false;
        }

        var rest = utf8[19..];
        if (rest[0] == (byte)'.')
        {
            var digits = rest[1..].IndexOfAnyExceptInRange((byte)'0', (byte)'9');
            if (digits < 0 || !DurationReader.TryParseNanos(rest.Slice(1, digits), out nanos))
            {
                return false;
            }

            rest = rest[(digits + 1)..];
        }

        if (!TryParseOffset(rest, out var offset))
        {
            return false;
        }

        var days = new DateOnly((int)year, (int)month, (int)day).DayNumber - UnixEpochDay;
        seconds = (days * 86_400L) + (long)((hour * 3600) + (minute * 60) + second) - offset;
        return seconds is >= MinSeconds and <= MaxSeconds;
    }

    private static bool TryParseOffset(ReadOnlySpan<byte> utf8, out long offset)
    {
        offset = 0;
        if (utf8.SequenceEqual("Z"u8))
        {
            return true;
        }

        if (utf8.Length != 6 || utf8[0] is not ((byte)'+' or (byte)'-') || utf8[3] != (byte)':'
            || !JsonToken.TryParseDigits(utf8.Slice(1, 2), 23, out var hours)
            || !JsonToken.TryParseDigits(utf8.Slice(4, 2), 59, out var minutes))
        {
            return false;
        }

        offset = (long)((hours * 3600) + (minutes * 60));
        if (utf8[0] == (byte)'-')
        {
            offset = -offset;
        }

        return true;
    }
}
