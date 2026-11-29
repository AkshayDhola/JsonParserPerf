using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Google.Protobuf.Reflection;
using JsonParserPerf.Options;
using NullValue = Google.Protobuf.WellKnownTypes.NullValue;

namespace JsonParserPerf.Protobuf.Deserialization.Values;

internal struct EnumReader<TEnum> : IValueReader<TEnum>
    where TEnum : struct, Enum
{
    private static readonly Utf8NameTable Names;

    private static readonly bool NullIsValue = typeof(TEnum) == typeof(NullValue);

    static EnumReader()
    {
        var fields = typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static);
        var entries = new (byte[], int)[fields.Length];

        for (var i = 0; i < fields.Length; i++)
        {
            entries[i] = (Encoding.UTF8.GetBytes(fields[i].GetCustomAttribute<OriginalNameAttribute>()?.Name ?? fields[i].Name),
                (int)fields[i].GetRawConstantValue()!);
        }

        Names = new Utf8NameTable(entries);
    }

    public static TEnum Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        if (NullIsValue && reader.TokenType == JsonTokenType.Null)
        {
            return default;
        }

        int number = reader.TokenType == JsonTokenType.String ?
            ReadName(ref reader) : Int32Reader.Read(ref reader, options);
        
        return MemoryMarshal.Cast<int, TEnum>(new ReadOnlySpan<int>(in number))[0];
    }

    private static int ReadName(ref Utf8JsonReader reader)
    {
        return JsonToken.TryGetRawBytes(reader, out var name) ? Lookup(name) : ReadEscapedName(ref reader);
    }

    // Kept apart so the scratch is not zeroed for every unescaped name.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ReadEscapedName(ref Utf8JsonReader reader)
    {
        return Lookup(JsonToken.UnescapedUtf8(reader, stackalloc byte[JsonToken.MaxStackBytes]));
    }

    private static int Lookup(ReadOnlySpan<byte> name)
    {
        return Names.TryGetValue(name, out var number) ? number : 0;
    }
}
