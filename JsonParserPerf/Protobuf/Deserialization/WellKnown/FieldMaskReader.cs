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
        var mask = new FieldMask();
        var remaining = JsonToken.UnescapedUtf8(reader, stackalloc byte[JsonToken.MaxStackBytes]);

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
        var upper = 0;
        foreach (var b in camel)
        {
            if (b == (byte)'_')
            {
                throw new JsonException("Field mask paths must be camelCase, not snake_case.");
            }

            if (char.IsAsciiLetterUpper((char)b))
            {
                upper++;
            }
        }

        if (upper == 0)
        {
            return JsonToken.DecodeUtf8(camel);
        }

        var length = camel.Length + upper;
        var snake = length <= JsonToken.MaxStackBytes ? stackalloc byte[JsonToken.MaxStackBytes] : new byte[length];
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

        return JsonToken.DecodeUtf8(snake[..length]);
    }
}
