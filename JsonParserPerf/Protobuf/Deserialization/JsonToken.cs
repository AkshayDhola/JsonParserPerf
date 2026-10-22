using System.Buffers.Text;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;
using JsonParserPerf.Options;

namespace JsonParserPerf.Protobuf.Deserialization;

internal static class JsonToken
{
    private const NumberStyles NumberStyle =
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;

    // Scratch size for short values (names, enums, timestamps, durations, field masks).
    public const int MaxStackBytes = 256;

    public static bool TryGetRawBytes(in Utf8JsonReader reader, out ReadOnlySpan<byte> bytes)
    {
        if (!reader.HasValueSequence && !reader.ValueIsEscaped)
        {
            bytes = reader.ValueSpan;
            return true;
        }

        bytes = default;
        return false;
    }

    public static ReadOnlySpan<byte> UnescapedUtf8(in Utf8JsonReader reader)
    {
        if (TryGetRawBytes(reader, out var bytes))
        {
            return bytes;
        }

        return Unescaped(reader);
    }

    // Raw bytes when unescaped; else unescapes into scratch, or onto the heap when scratch is too small.
    public static ReadOnlySpan<byte> UnescapedUtf8(in Utf8JsonReader reader, Span<byte> scratch)
    {
        if (TryGetRawBytes(reader, out var bytes))
        {
            return bytes;
        }

        // Unescaping never grows the value, so the raw length is enough.
        return RawLength(reader) <= scratch.Length ? scratch[..reader.CopyString(scratch)] : Unescaped(reader);
    }

    // Utf8JsonReader does not validate raw string bytes, so malformed UTF-8 is rejected here, not replaced.
    public static string DecodeUtf8(ReadOnlySpan<byte> utf8)
    {
        if (Ascii.IsValid(utf8))
        {
            return Encoding.Latin1.GetString(utf8);
        }

        if (!Utf8.IsValid(utf8))
        {
            throw new JsonException("Value is not valid UTF-8.");
        }

        return Encoding.UTF8.GetString(utf8);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static ReadOnlySpan<byte> Unescaped(in Utf8JsonReader reader)
    {
        // Unescaping never grows the value, so the raw length is enough.
        var buffer = new byte[RawLength(reader)];
        return buffer.AsSpan(0, reader.CopyString(buffer));
    }

    public static int RawLength(in Utf8JsonReader reader)
    {
        return reader.HasValueSequence ? checked((int)reader.ValueSequence.Length) : reader.ValueSpan.Length;
    }

    // Plain ASCII digits only: no sign, no whitespace, at least one digit. Stops past max, so it never overflows.
    public static bool TryParseDigits(ReadOnlySpan<byte> digits, ulong max, out ulong value)
    {
        value = 0;
        if (digits.IsEmpty)
        {
            return false;
        }

        foreach (var b in digits)
        {
            var digit = (uint)(b - '0');
            if (digit > 9)
            {
                return false;
            }

            value = (value * 10) + digit;
            if (value > max)
            {
                return false;
            }
        }

        return true;
    }

    // Utf8Parser reads plain integers fast; exponents, decimals, and overflow take the exact INumber path.
    public static bool TryReadInt32(in Utf8JsonReader reader, out int value)
    {
        var text = NumberText(reader);
        return (Utf8Parser.TryParse(text, out value, out var consumed) && consumed == text.Length)
               || int.TryParse(text, NumberStyle, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryReadUInt32(in Utf8JsonReader reader, out uint value)
    {
        var text = NumberText(reader);
        return (Utf8Parser.TryParse(text, out value, out var consumed) && consumed == text.Length)
               || uint.TryParse(text, NumberStyle, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryReadInt64(in Utf8JsonReader reader, out long value)
    {
        var text = NumberText(reader);
        return (Utf8Parser.TryParse(text, out value, out var consumed) && consumed == text.Length)
               || long.TryParse(text, NumberStyle, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryReadUInt64(in Utf8JsonReader reader, out ulong value)
    {
        var text = NumberText(reader);
        return (Utf8Parser.TryParse(text, out value, out var consumed) && consumed == text.Length)
               || ulong.TryParse(text, NumberStyle, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryReadNumber<T>(in Utf8JsonReader reader, out T value) where T : struct, INumberBase<T>
    {
        return T.TryParse(NumberText(reader), NumberStyle, CultureInfo.InvariantCulture, out value);
    }

    // Empty for tokens that cannot hold a number, which every parser rejects.
    private static ReadOnlySpan<byte> NumberText(in Utf8JsonReader reader)
    {
        return reader.TokenType is JsonTokenType.Number or JsonTokenType.String or JsonTokenType.PropertyName
            ? UnescapedUtf8(reader)
            : default;
    }

    // Utf8Parser reads plain decimals fast; anything it does not fully consume takes the exact INumber path.
    public static bool TryReadDouble(in Utf8JsonReader reader, out double value)
    {
        var text = NumberText(reader);
        if (!(Utf8Parser.TryParse(text, out value, out var consumed) && consumed == text.Length)
            && !double.TryParse(text, NumberStyle, CultureInfo.InvariantCulture, out value))
        {
            return false;
        }

        if (double.IsFinite(value))
        {
            return true;
        }

        return reader.TokenType == JsonTokenType.String
               && (reader.ValueTextEquals("NaN"u8) || reader.ValueTextEquals("Infinity"u8)
                   || reader.ValueTextEquals("-Infinity"u8));
    }

    public static void CheckDepth(in Utf8JsonReader reader, ProtobufParserOptions options)
    {
        if (reader.CurrentDepth > options.RecursionLimit)
        {
            throw new JsonException(
                $"JSON nesting goes deeper than the parser's recursion limit of {options.RecursionLimit}.");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static JsonException InvalidValue(string type)
    {
        return new JsonException($"Value is not a valid protobuf {type}.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static JsonException UnexpectedToken(JsonTokenType expected, JsonTokenType found, string type)
    {
        var kind = expected switch
        {
            JsonTokenType.String => "a string",
            JsonTokenType.StartObject => "an object",
            JsonTokenType.StartArray => "an array",
            _ => expected.ToString(),
        };

        return new JsonException($"Expected {kind} for {type} but found {found}.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static JsonException ExpectedArray(JsonTokenType found)
    {
        return new JsonException($"Expected an array for a repeated field but found {found}.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static JsonException ExpectedMap(JsonTokenType found)
    {
        return new JsonException($"Expected an object for a map field but found {found}.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static JsonException TruncatedRepeated()
    {
        return new JsonException("Unexpected end of JSON inside a repeated field.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static JsonException TruncatedMap()
    {
        return new JsonException("Unexpected end of JSON inside a map field.");
    }
}
