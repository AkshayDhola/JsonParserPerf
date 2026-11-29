using System.Collections.Concurrent;
using System.Text.Json;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Google.Protobuf.WellKnownTypes;
using JsonParserPerf.Options;
using JsonParserPerf.Protobuf.Deserialization.Values;

namespace JsonParserPerf.Protobuf.Deserialization.WellKnown;

internal struct AnyReader : IValueReader<Any>
{
    private static readonly ConcurrentDictionary<RuntimeTypeHandle, IProtobufJsonParser> ParsersByTypeHandle = new();

    public static JsonTokenType Token => JsonTokenType.StartObject;

    public static Any Read(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        // Canonical output writes @type first, which lets the payload stream straight into its message reader.
        if (TryReadTypeFirst(ref reader, options, out var any))
        {
            return any;
        }

        return ReadScanned(ref reader, options);
    }

    private static bool TryReadTypeFirst(ref Utf8JsonReader reader, ProtobufParserOptions options, out Any any)
    {
        any = null!;

        // Probe on a copy so a payload with @type elsewhere leaves the real reader untouched.
        var probe = reader;

        if (!probe.Read() || probe.TokenType != JsonTokenType.PropertyName || !probe.ValueTextEquals("@type"u8)
            || !probe.Read() || probe.TokenType != JsonTokenType.String)
        {
            return false;
        }

        var payloadParser = ResolvePayloadParser(ref probe, options, out var typeUrl);
        IMessage payload;

        if (payloadParser.IsWellKnownType)
        {
            if (!probe.Read() || probe.TokenType != JsonTokenType.PropertyName || !probe.ValueTextEquals("value"u8)
                || !probe.Read())
            {
                return false;
            }

            payload = payloadParser.ParseMessage(ref probe, options);

            if (!probe.Read() || probe.TokenType != JsonTokenType.EndObject)
            {
                return false;
            }
        }
        else
        {
            payload = payloadParser.ParseFields(ref probe, options);
        }

        reader = probe;
        any = new Any { TypeUrl = typeUrl, Value = payload.ToByteString() };
        return true;
    }

    // @type is not first: find it, and the value of a well-known payload, on a copy, then parse in place.
    private static Any ReadScanned(ref Utf8JsonReader reader, ProtobufParserOptions options)
    {
        var scan = reader;
        var value = scan;
        var hasValue = false;
        string? typeUrl = null;
        IProtobufJsonParser? payloadParser = null;

        while (scan.Read() && scan.TokenType == JsonTokenType.PropertyName)
        {
            if (scan.ValueTextEquals("@type"u8))
            {
                if (!scan.Read() || scan.TokenType != JsonTokenType.String)
                {
                    throw MissingType();
                }

                payloadParser = ResolvePayloadParser(ref scan, options, out typeUrl);
                continue;
            }

            var isValue = scan.ValueTextEquals("value"u8);
            scan.Read();
            if (isValue)
            {
                value = scan;
                hasValue = true;
            }

            scan.Skip();
        }

        if (payloadParser is null || typeUrl is null)
        {
            throw MissingType();
        }

        IMessage payload;
        if (payloadParser.IsWellKnownType)
        {
            if (!hasValue)
            {
                throw new JsonException($"Any of type '{typeUrl}' is missing its value member.");
            }

            payload = payloadParser.ParseMessage(ref value, options);
            reader.Skip();
        }
        else
        {
            // @type is not a field name, so the payload parser skips it like any unknown member.
            payload = payloadParser.ParseFields(ref reader, options);
        }

        return new Any { TypeUrl = typeUrl, Value = payload.ToByteString() };
    }

    private static JsonException MissingType()
    {
        return new JsonException("Any is missing its @type member.");
    }

    // Reader is on the @type string.
    private static IProtobufJsonParser ResolvePayloadParser(
        ref Utf8JsonReader reader, ProtobufParserOptions options, out string typeUrl)
    {
        var raw = JsonToken.TryGetRawBytes(reader, out var utf8);
        if (raw && options.AnyTypes.TryGet(utf8, out typeUrl, out var cached))
        {
            return cached;
        }

        typeUrl = Utf8StringReader.ReadText(ref reader, options);
        var parser = ResolvePayloadParser(typeUrl, options);
        if (raw)
        {
            options.AnyTypes.Add(utf8, typeUrl, parser);
        }

        return parser;
    }

    private static IProtobufJsonParser ResolvePayloadParser(string typeUrl, ProtobufParserOptions options)
    {
        var typeName = typeUrl[(typeUrl.LastIndexOf('/') + 1)..];
        var descriptor = options.TypeRegistry.Find(typeName)
                         ?? throw new JsonException($"Type '{typeUrl}' is not in the parser's type registry.");
        return ParsersByTypeHandle.GetOrAdd(descriptor.ClrType.TypeHandle, static h =>
            (IProtobufJsonParser)typeof(ProtobufJsonParser<>).MakeGenericType(global::System.Type.GetTypeFromHandle(h)!)
                .GetField(nameof(ProtobufJsonParser<Empty>.Instance))!.GetValue(null)!);
    }
}
