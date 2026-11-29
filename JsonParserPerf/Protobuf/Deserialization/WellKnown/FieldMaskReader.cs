using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Google.Protobuf.WellKnownTypes;
using JsonParserPerf.Options;
using JsonParserPerf.Protobuf.Deserialization.Values;

namespace JsonParserPerf.Protobuf.Deserialization.WellKnown;

internal struct FieldMaskReader : IValueReader<FieldMask>
{
    public static JsonTokenType Token => JsonTokenType.String;

    public static FieldMask Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        return JsonToken.TryGetRawBytes(reader, out var utf8) ? Parse(utf8) : ReadEscaped(ref reader);
    }

    // Kept apart so the scratch is not zeroed for every unescaped value.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static FieldMask ReadEscaped(ref Utf8JsonReader reader)
    {
        return Parse(JsonToken.UnescapedUtf8(reader, stackalloc byte[JsonToken.MaxStackBytes]));
    }

    private static FieldMask Parse(ReadOnlySpan<byte> remaining)
    {
        var mask = new FieldMask();

        // Same as Google: split on commas and drop empty paths, with no trimming.
        while (!remaining.IsEmpty)
        {
            var comma = remaining.IndexOf((byte)',');
            var path = comma < 0 ? remaining : remaining[..comma];
            remaining = comma < 0 ? default : remaining[(comma + 1)..];

            if (!path.IsEmpty)
            {
                mask.Paths.Add(ToSnakeCase(path));
            }
        }

        return mask;
    }

    private static string ToSnakeCase(ReadOnlySpan<byte> camel)
    {
        // Vectorized searches for '_' and the first capital; most paths are ASCII and are written straight
        // into the string, with no scratch buffer to zero or decode.
        if (camel.Contains((byte)'_'))
        {
            throw new JsonException("Field mask paths must be camelCase, not snake_case.");
        }

        var first = camel.IndexOfAnyInRange((byte)'A', (byte)'Z');
        if (first < 0)
        {
            return JsonToken.DecodeUtf8(camel);
        }

        var upper = 0;
        foreach (var b in camel[first..])
        {
            if (char.IsAsciiLetterUpper((char)b))
            {
                upper++;
            }
        }

        if (!Ascii.IsValid(camel))
        {
            return ToSnakeCaseUtf8(camel, camel.Length + upper);
        }

        return string.Create(camel.Length + upper, camel, static (snake, ascii) =>
        {
            var i = 0;
            foreach (var b in ascii)
            {
                if (char.IsAsciiLetterUpper((char)b))
                {
                    snake[i++] = '_';
                    snake[i++] = (char)(b | 0x20);
                }
                else
                {
                    snake[i++] = (char)b;
                }
            }
        });
    }

    // Non-ASCII paths go through UTF-8, so malformed bytes are rejected as they are elsewhere.
    private static string ToSnakeCaseUtf8(ReadOnlySpan<byte> camel, int length)
    {
        byte[]? rented = null;
        var snake = length <= JsonToken.MaxStackBytes
            ? stackalloc byte[JsonToken.MaxStackBytes]
            : rented = ArrayPool<byte>.Shared.Rent(length);
        var i = 0;
        foreach (var b in camel)
        {
            if (char.IsAsciiLetterUpper((char)b))
            {
                snake[i++] = (byte)'_';
                snake[i++] = (byte)(b | 0x20);
            }
            else
            {
                snake[i++] = b;
            }
        }

        var path = JsonToken.DecodeUtf8(snake[..length]);

        if (rented is not null)
        {
            ArrayPool<byte>.Shared.Return(rented);
        }

        return path;
    }
}
