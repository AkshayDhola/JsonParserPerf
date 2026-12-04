using System.Text.Json;
using Google.Protobuf;
using JsonParserPerf.PerfData;
using JsonParserPerf.ProtobufDataModels;
using JsonParserPerf.Options;
using JsonParserPerf.Protobuf.Deserialization;
using LineTrace;

namespace JsonParserPerf.LineTrace;

public class LargeModelDeserializationCases
{
    private static readonly LargePayload Source = BenchmarkData.Large(items: 200);
    private static readonly byte[] Binary = Source.ToByteArray();
    private static readonly string Json = BenchmarkData.Formatter.Format(Source);

    private static readonly byte[] Utf8Json = System.Text.Encoding.UTF8.GetBytes(Json);
    private static readonly ProtobufParserOptions ParserOptions = new(BenchmarkData.Registry);

    private IMessage? _sink;

    private static LargePayload ParseDirect()
    {
        var reader = new Utf8JsonReader(Utf8Json);
        reader.Read();
        return ProtobufJsonParser<LargePayload>.Instance.ParseObject(ref reader, ParserOptions);
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public void Binary_ParseFrom()
    {
        _sink = LargePayload.Parser.ParseFrom(Binary);
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public void Json_OurParser()
    {
        _sink = JsonSerializer.Deserialize<LargePayload>(Json, BenchmarkData.SerializerOptions)!;
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public void Json_OurParserUtf8()
    {
        _sink = JsonSerializer.Deserialize<LargePayload>(Utf8Json, BenchmarkData.SerializerOptions)!;
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public async Task Json_OurParserStream()
    {
        using var stream = new MemoryStream(Utf8Json, writable: false);
        _sink = (await JsonSerializer.DeserializeAsync<LargePayload>(stream, BenchmarkData.SerializerOptions))!;
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public void Json_GoogleParser()
    {
        _sink = BenchmarkData.GoogleParser.Parse<LargePayload>(Json);
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public void Json_OurParserDirect()
    {
        _sink = ParseDirect();
    }
}
