using System.Reflection.Emit;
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

    // new T() in shared generic code goes through Activator; an emitted delegate is about twice as fast.
    private readonly Func<T> _create;

    private FieldBinding<T>[]? _fields;

    private ProtobufJsonParser()
    {
        _descriptor = new T().Descriptor;
        _wellKnownParser = WellKnownReaderRegistry.ReaderOf<T>();
        _names = BindNames(_descriptor);
        ParseMessage = _wellKnownParser ?? ParseObject;

        // Well-known types have their own readers and never build through ParseFields.
        _create = _wellKnownParser is null && RuntimeFeature.IsDynamicCodeSupported ? EmitCreate() : static () => new T();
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
        var message = _create();
        var next = 0;
        var seenOneofs = new SeenOneofs();

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject)
            {
                return message;
            }

            var index = FindField(ref reader, names, next);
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

    private static int FindField(ref Utf8JsonReader reader, Utf8NameTable names, int expected)
    {
        if (!JsonToken.TryGetRawBytes(reader, out var name))
        {
            return FindEscapedField(ref reader, names);
        }

        // Entry i is the JSON name of field i, so JSON in field order hits here without hashing. JsonFormatter omits
        // default values, so the next one or two fields are tried too.
        if (names.TryGetValueAt(expected, name, out var index)
            || names.TryGetValueAt(expected + 1, name, out index)
            || names.TryGetValueAt(expected + 2, name, out index))
        {
            return index;
        }

        return names.TryGetValue(name, out index) ? index : -1;
    }

    // Kept apart so the scratch is not zeroed for every unescaped name.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int FindEscapedField(ref Utf8JsonReader reader, Utf8NameTable names)
    {
        var name = JsonToken.UnescapedUtf8(reader, stackalloc byte[JsonToken.MaxStackBytes]);
        return names.TryGetValue(name, out var index) ? index : -1;
    }

    // DynamicMethod costs far less to build than an Expression lambda, and runs as fast. Closed over null, so the
    // call skips the shuffle thunk of an open static delegate.
    private static Func<T> EmitCreate()
    {
        var method = new DynamicMethod("Create", typeof(T), [typeof(object)], typeof(T).Module, skipVisibility: true);
        var il = method.GetILGenerator();
        il.Emit(OpCodes.Newobj, typeof(T).GetConstructor(Type.EmptyTypes)!);
        il.Emit(OpCodes.Ret);
        return method.CreateDelegate<Func<T>>(null);
    }

    // Field-number order, the order JsonFormatter writes, so the expected-next guess in FindField hits.
    private static FieldBinding<T>[] BindFields(MessageDescriptor descriptor)
    {
        var fields = descriptor.Fields.InFieldNumberOrder();
        var bindings = new FieldBinding<T>[fields.Count];

        for (var i = 0; i < bindings.Length; i++)
        {
            bindings[i] = FieldBinding<T>.Create(fields[i]);
        }

        return bindings;
    }

    // JSON and proto names map to the field index, the order BindFields uses. JSON names come first, so entry i
    // is the JSON name of field i.
    private static Utf8NameTable BindNames(MessageDescriptor descriptor)
    {
        var fields = descriptor.Fields.InFieldNumberOrder();
        var entries = new (byte[], int)[fields.Count * 2];

        for (var i = 0; i < fields.Count; i++)
        {
            entries[i] = (Encoding.UTF8.GetBytes(fields[i].JsonName), i);
            entries[fields.Count + i] = (Encoding.UTF8.GetBytes(fields[i].Name), i);
        }

        return new Utf8NameTable(entries);
    }
}
