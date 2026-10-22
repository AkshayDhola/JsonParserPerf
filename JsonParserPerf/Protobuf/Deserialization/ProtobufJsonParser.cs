using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using JsonParserPerf.Options;
using JsonParserPerf.Protobuf.Deserialization.Fields;
using JsonParserPerf.Protobuf.Deserialization.Values;
using JsonParserPerf.Protobuf.Deserialization.WellKnown;

namespace JsonParserPerf.Protobuf.Deserialization;

internal sealed class ProtobufJsonParser<T> : IProtobufJsonParser
    where T : class, IMessage<T>, new()
{
    public static readonly ProtobufJsonParser<T> Instance = new();

    private readonly MessageDescriptor _descriptor;
    private readonly ReadValueFunc<T>? _wellKnownParser;
    private readonly Utf8NameTable _names;

    private FieldBinding<T>[]? _fields;

    private ProtobufJsonParser()
    {
        _descriptor = new T().Descriptor;
        _wellKnownParser = WellKnownReaderRegistry.ReaderOf<T>();
        _names = BindNames(_descriptor);
        ParseMessage = _wellKnownParser ?? ParseObject;
    }

    public bool IsWellKnownType => _wellKnownParser is not null;

    internal ReadValueFunc<T> ParseMessage { get; }

    private FieldBinding<T>[] Fields => _fields ??= BindFields(_descriptor);

    IMessage IProtobufJsonParser.ParseMessage(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        return ParseMessage(ref reader, options);
    }

    IMessage IProtobufJsonParser.ParseFields(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        return ParseFields(ref reader, options);
    }

    internal T ParseObject(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
        {
            throw ExpectedObject(reader.TokenType);
        }

        JsonToken.CheckDepth(reader, options);
        return ParseFields(ref reader, options);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private JsonException ExpectedObject(JsonTokenType found)
    {
        return new JsonException($"Expected an object for '{_descriptor.FullName}' but found {found}.");
    }

    private T ParseFields(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        var fields = Fields;
        var names = _names;
        var message = new T();
        var next = 0;
        var seenOneofs = new SeenOneofs();

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return message;
            }

            var index = FindField(ref reader, fields, names, next);
            reader.Read();

            if (index < 0)
            {
                reader.Skip();
                continue;
            }

            next = index + 1;
            var field = fields[index];

            // JSON may name one member of a oneof, a null one included; Google rejects a second, so this does too.
            if (field.OneofIndex >= 0 && !seenOneofs.TryAdd(field.OneofIndex))
            {
                throw DuplicateOneof(field.OneofIndex);
            }

            field.Read(ref reader, message, options);
        }

        throw Truncated();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private JsonException DuplicateOneof(int oneofIndex)
    {
        return new JsonException(
            $"Multiple values given for the oneof '{_descriptor.Oneofs[oneofIndex].Name}' of '{_descriptor.FullName}'.");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private JsonException Truncated()
    {
        return new JsonException($"Unexpected end of JSON while reading '{_descriptor.FullName}'.");
    }

    private static int FindField(ref Utf8JsonReader reader, FieldBinding<T>[] fields, Utf8NameTable names, int expected)
    {
        var name = JsonToken.UnescapedUtf8(reader, stackalloc byte[JsonToken.MaxStackBytes]);
        if (expected < fields.Length && name.SequenceEqual(fields[expected].JsonName))
        {
            return expected;
        }

        return names.TryGetValue(name, out var index) ? index : -1;
    }

    private static FieldBinding<T>[] BindFields(MessageDescriptor descriptor)
    {
        var fields = descriptor.Fields.InDeclarationOrder();
        var bindings = new FieldBinding<T>[fields.Count];

        for (var i = 0; i < bindings.Length; i++)
        {
            bindings[i] = FieldBinding<T>.Create(fields[i]);
        }

        return bindings;
    }

    // JSON and proto names map to the declaration index, the order BindFields uses.
    private static Utf8NameTable BindNames(MessageDescriptor descriptor)
    {
        var fields = descriptor.Fields.InDeclarationOrder();
        var entries = new (byte[], int)[fields.Count * 2];

        for (var i = 0; i < fields.Count; i++)
        {
            entries[i * 2] = (Encoding.UTF8.GetBytes(fields[i].JsonName), i);
            entries[i * 2 + 1] = (Encoding.UTF8.GetBytes(fields[i].Name), i);
        }

        return new Utf8NameTable(entries);
    }
}
