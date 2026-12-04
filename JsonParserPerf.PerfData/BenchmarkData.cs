using System.Security.Cryptography;
using System.Text.Json;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Google.Protobuf.WellKnownTypes;
using JsonParserPerf.Options;
using JsonParserPerf.Protobuf.Json;
using JsonParserPerf.ProtobufDataModels;

namespace JsonParserPerf.PerfData;

/// <summary>Shared inputs for the Benchmarks and LineTrace projects.</summary>
public static class BenchmarkData
{
    private static readonly string[] FirstNames =
        ["Aarav", "Sofia", "Liam", "Mei", "Noah", "Amara", "Lucas", "Priya", "Mateo", "Yuki", "Elena", "Omar"];

    private static readonly string[] LastNames =
        ["Sharma", "García", "Smith", "Chen", "Müller", "Okafor", "Rossi", "Kim", "Silva", "Novak", "Haddad"];

    private static readonly string[] Countries = ["IN", "US", "DE", "BR", "JP", "NG", "IT", "KR", "FR", "GB"];

    private static readonly string[] Tags =
        ["premium", "newsletter", "beta", "churn-risk", "enterprise", "mobile", "referral", "vip"];

    public static TypeRegistry Registry { get; } = TypeRegistry.FromFiles(
        EnumTypesReflection.Descriptor,
        LargePayloadReflection.Descriptor,
        MapTypesReflection.Descriptor,
        MessageTypesReflection.Descriptor,
        OneofTypesReflection.Descriptor,
        ScalarTypesReflection.Descriptor,
        SimplePayloadReflection.Descriptor,
        WellKnownTypesReflection.Descriptor);

    public static JsonFormatter Formatter { get; } =
        new(JsonFormatter.Settings.Default.WithTypeRegistry(Registry));

    public static JsonParser GoogleParser { get; } =
        new(JsonParser.Settings.Default.WithIgnoreUnknownFields(true).WithTypeRegistry(Registry));

    public static JsonSerializerOptions SerializerOptions { get; } = new()
    {
        Converters = { new ProtobufJsonConverterFactory(new ProtobufParserOptions(Registry)) },
    };

    public static CustomerList Customers(int count)
    {
        var list = new CustomerList();

        for (var i = 0; i < count; i++)
        {
            var first = Pick(FirstNames);
            var last = Pick(LastNames);

            var customer = new Customer
            {
                Id = 100_000 + i,
                Name = $"{first} {last}",
                Email = $"{first.ToLowerInvariant()}.{last.ToLowerInvariant()}{i}@example.com",
                Country = Pick(Countries),
                Age = RandomNumberGenerator.GetInt32(18, 81),
                Balance = Math.Round(RandomDouble() * 25_000, 2),
                Active = RandomNumberGenerator.GetInt32(0, 2) == 0,
            };

            var tagCount = RandomNumberGenerator.GetInt32(0, 5);

            for (var t = 0; t < tagCount; t++)
            {
                customer.Tags.Add(Pick(Tags));
            }

            list.Customers.Add(customer);
        }

        return list;
    }

    public static LargePayload Large(int items)
    {
        var payload = new LargePayload
        {
            PayloadNameField = "nightly-export",
            RecursiveMessageField = Recursive(depth: 6),
        };

        for (var i = 0; i < items; i++)
        {
            payload.ScalarTypesFields.Add(Scalars(i));
            payload.RepeatedScalarTypesFields.Add(RepeatedScalars());
            payload.EnumTypesFields.Add(Enums());
            payload.WellKnownTypesFields.Add(WellKnown(i));
            payload.MapValueTypesFields.Add(MapValues(i));
            payload.MessageTypesMap[$"entry-{i}"] = Messages(i);
        }

        return payload;
    }

    private static ScalarTypes Scalars(int i)
    {
        return new ScalarTypes
        {
            DoubleField = Math.Round(RandomDouble() * 1_000, 4),
            FloatField = (float)Math.Round(RandomDouble() * 100, 2),
            Int32Field = RandomNumberGenerator.GetInt32(-1_000_000, 1_000_000),
            Int64Field = RandomInt64(-10_000_000_000L, 10_000_000_000L),
            Uint32Field = (uint)RandomNumberGenerator.GetInt32(0, int.MaxValue),
            Uint64Field = (ulong)RandomInt64(0, long.MaxValue),
            Sint32Field = RandomNumberGenerator.GetInt32(-500, 500),
            Sint64Field = RandomInt64(-500_000, 500_000),
            Fixed32Field = (uint)RandomNumberGenerator.GetInt32(0, int.MaxValue),
            Fixed64Field = (ulong)RandomInt64(0, long.MaxValue),
            Sfixed32Field = RandomNumberGenerator.GetInt32(-100, 100),
            Sfixed64Field = RandomInt64(-100_000, 100_000),
            BoolField = RandomNumberGenerator.GetInt32(0, 2) == 0,
            StringField = $"record {i} — {Pick(FirstNames)}",
            BytesField = ByteString.CopyFrom(RandomBytes(24)),
        };
    }

    private static RepeatedScalarTypes RepeatedScalars()
    {
        var message = new RepeatedScalarTypes();

        for (var i = 0; i < 5; i++)
        {
            message.DoubleFields.Add(Math.Round(RandomDouble() * 100, 3));
            message.Int32Fields.Add(RandomNumberGenerator.GetInt32(-1000, 1000));
            message.Int64Fields.Add(RandomInt64(0, 1_000_000_000_000L));
            message.BoolFields.Add(RandomNumberGenerator.GetInt32(0, 2) == 0);
            message.StringFields.Add(Pick(Tags));
        }

        message.BytesFields.Add(ByteString.CopyFrom(RandomBytes(8)));

        return message;
    }

    private static EnumTypes Enums()
    {
        var message = new EnumTypes
        {
            TopLevelEnumField = (TopLevelEnum)RandomNumberGenerator.GetInt32(0, 3),
            NestedEnumField = (EnumTypes.Types.NestedEnum)RandomNumberGenerator.GetInt32(0, 3),
        };

        message.TopLevelEnumFields.Add(
            [TopLevelEnum.First, TopLevelEnum.Second, TopLevelEnum.Negative]);

        message.TopLevelEnumMap["primary"] = TopLevelEnum.First;
        message.TopLevelEnumMap["fallback"] = TopLevelEnum.Second;

        return message;
    }

    private static WellKnownTypes WellKnown(int i)
    {
        var createdAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            .AddSeconds(RandomNumberGenerator.GetInt32(0, 20_000_000));

        return new WellKnownTypes
        {
            DoubleValueField = Math.Round(RandomDouble() * 50, 2),
            FloatValueField = 1.5f,
            Int64ValueField = RandomInt64(0, 1_000_000_000),
            Uint64ValueField = (ulong)RandomInt64(0, 1_000_000),
            Int32ValueField = RandomNumberGenerator.GetInt32(0, 1000),
            Uint32ValueField = (uint)RandomNumberGenerator.GetInt32(0, 1000),
            BoolValueField = true,
            StringValueField = Pick(Countries),
            BytesValueField = ByteString.CopyFrom(RandomBytes(12)),
            TimestampField = Timestamp.FromDateTime(
                createdAt.AddTicks(RandomInt64(0, 10_000_000))),
            DurationField = Duration.FromTimeSpan(
                TimeSpan.FromMilliseconds(RandomNumberGenerator.GetInt32(1, 90_000))),
            FieldMaskField = new FieldMask
            {
                Paths = { "string_value_field", "timestamp_field" },
            },
            StructField = new Struct
            {
                Fields =
                {
                    ["source"] = Value.ForString("import"),
                    ["attempt"] = Value.ForNumber(RandomNumberGenerator.GetInt32(1, 4)),
                    ["retry"] = Value.ForBool(false),
                    ["labels"] = Value.ForList(
                        Value.ForString("eu"),
                        Value.ForString("batch")),
                },
            },
            ValueField = Value.ForNumber(i),
            ListValueField = new ListValue
            {
                Values =
                {
                    Value.ForNumber(1),
                    Value.ForString("two"),
                    Value.ForNull(),
                },
            },
            AnyField = Any.Pack(
                new LeafMessage
                {
                    LeafStringField = $"leaf-{i}",
                    LeafInt32Field = i,
                }),
            EmptyField = new Empty(),
            NullValueField = NullValue.NullValue,
        };
    }

    private static MapValueTypes MapValues(int i)
    {
        var message = new MapValueTypes();

        for (var k = 0; k < 3; k++)
        {
            var key = $"key-{k}";

            message.DoubleValueMap[key] = Math.Round(RandomDouble(), 4);
            message.Int32ValueMap[key] = RandomNumberGenerator.GetInt32(0, int.MaxValue);
            message.Int64ValueMap[key] = RandomInt64(0, long.MaxValue);
            message.BoolValueMap[key] = k % 2 == 0;
            message.StringValueMap[key] = Pick(LastNames);
            message.BytesValueMap[key] = ByteString.CopyFrom(RandomBytes(6));
            message.EnumValueMap[key] = TopLevelEnum.Second;
            message.MessageValueMap[key] = new LeafMessage
            {
                LeafStringField = $"m{i}-{k}",
                LeafInt32Field = k,
            };
        }

        return message;
    }

    private static MessageTypes Messages(int i)
    {
        var message = new MessageTypes
        {
            LeafMessageField = new LeafMessage
            {
                LeafStringField = Pick(FirstNames),
                LeafInt32Field = i,
            },
            NestedMessageField = new MessageTypes.Types.NestedMessage
            {
                NestedStringField = Pick(Countries),
                NestedLeafMessageField = new LeafMessage
                {
                    LeafInt32Field = RandomNumberGenerator.GetInt32(0, 100),
                },
            },
        };

        message.LeafMessageFields.Add(new LeafMessage { LeafStringField = "a" });
        message.LeafMessageFields.Add(
            new LeafMessage { LeafStringField = "b", LeafInt32Field = 2 });

        message.LeafMessageMap["first"] = new LeafMessage { LeafInt32Field = 1 };

        return message;
    }

    private static RecursiveMessage Recursive(int depth)
    {
        var node = new RecursiveMessage { NameField = $"level-{depth}" };

        if (depth > 0)
        {
            node.ChildField = Recursive(depth - 1);
            node.ChildFields.Add(
                new RecursiveMessage { NameField = $"leaf-{depth}" });
        }

        return node;
    }

    private static string Pick(string[] values)
    {
        return values[RandomNumberGenerator.GetInt32(values.Length)];
    }

    private static double RandomDouble()
    {
        return RandomNumberGenerator.GetInt32(0, 1_000_000) / 1_000_000d;
    }

    private static long RandomInt64(long minValue, long maxValue)
    {
        if (minValue >= maxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(maxValue));
        }

        var range = (ulong)(maxValue - minValue);
        var limit = ulong.MaxValue - (ulong.MaxValue % range);
        Span<byte> bytes = stackalloc byte[sizeof(ulong)];

        ulong value;

        do
        {
            RandomNumberGenerator.Fill(bytes);
            value = BitConverter.ToUInt64(bytes);
        }
        while (value >= limit);

        return minValue + (long)(value % range);
    }

    private static byte[] RandomBytes(int length)
    {
        return RandomNumberGenerator.GetBytes(length);
    }
}