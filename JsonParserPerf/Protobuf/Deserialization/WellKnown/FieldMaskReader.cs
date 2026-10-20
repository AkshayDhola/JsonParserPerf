using System.Text.Json;
using Google.Protobuf.WellKnownTypes;
using JsonParserPerf.Options;
using JsonParserPerf.Protobuf.Deserialization.Values;

namespace JsonParserPerf.Protobuf.Deserialization.WellKnown;

internal struct FieldMaskReader : IValueReader<FieldMask>
{
    private const int MaxStackChars = 256;

    public static JsonTokenType Token => JsonTokenType.String;

    public static FieldMask Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        var mask = new FieldMask();
        var remaining = reader.GetString().AsSpan();

        // Same as Google: split on commas and drop empty paths, with no trimming.
        while (!remaining.IsEmpty)
        {
            var comma = remaining.IndexOf(',');
            var path = comma < 0 ? remaining : remaining[..comma];
            remaining = comma < 0 ? default : remaining[(comma + 1)..];

            if (!path.IsEmpty)
            {
                mask.Paths.Add(ToSnakeCase(path));
            }
        }

        return mask;
    }

    private static string ToSnakeCase(ReadOnlySpan<char> camel)
    {
        var upper = 0;
        foreach (var c in camel)
        {
            if (c == '_')
            {
                throw new JsonException("Field mask paths must be camelCase, not snake_case.");
            }

            if (char.IsAsciiLetterUpper(c))
            {
                upper++;
            }
        }

        if (upper == 0)
        {
            return new string(camel);
        }

        var length = camel.Length + upper;
        var snake = length <= MaxStackChars ? stackalloc char[MaxStackChars] : new char[length];
        var i = 0;
        foreach (var c in camel)
        {
            if (char.IsAsciiLetterUpper(c))
            {
                snake[i++] = '_';
                snake[i++] = char.ToLowerInvariant(c);
            }
            else
            {
                snake[i++] = c;
            }
        }

        return new string(snake[..length]);
    }
}
