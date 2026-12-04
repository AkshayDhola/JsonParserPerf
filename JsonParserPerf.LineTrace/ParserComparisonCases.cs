using System.Text.Json;
using Google.Protobuf;
using JsonParserPerf.PerfData;
using JsonParserPerf.ProtobufDataModels;
using JsonParserPerf.Options;
using JsonParserPerf.Protobuf.Deserialization;
using LineTrace;

namespace JsonParserPerf.LineTrace;

public class ParserComparisonCases
{
    private static readonly CustomerList Source = BenchmarkData.Customers(count: 500);
    private static readonly string Json = BenchmarkData.Formatter.Format(Source);

    private static readonly byte[] Utf8Json = System.Text.Encoding.UTF8.GetBytes(Json);
    private static readonly ProtobufParserOptions ParserOptions = new(BenchmarkData.Registry);

    private IMessage? _sink;

    private static CustomerList ParseDirect()
    {
        var reader = new Utf8JsonReader(Utf8Json);
        reader.Read();
        return ProtobufJsonParser<CustomerList>.Instance.ParseObject(ref reader, ParserOptions);
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public void Google_JsonParser()
    {
        _sink = BenchmarkData.GoogleParser.Parse<CustomerList>(Json);
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public void Ours_JsonSerializer()
    {
        _sink = JsonSerializer.Deserialize<CustomerList>(Json, BenchmarkData.SerializerOptions)!;
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public void Ours_JsonSerializerUtf8()
    {
        _sink = JsonSerializer.Deserialize<CustomerList>(Utf8Json, BenchmarkData.SerializerOptions)!;
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public async Task Ours_JsonSerializerStream()
    {
        using var stream = new MemoryStream(Utf8Json, writable: false);
        _sink = (await JsonSerializer.DeserializeAsync<CustomerList>(stream, BenchmarkData.SerializerOptions))!;
    }

    [LineTrace(Iterations = 10, Warmup = 3, IncludeProjectReferences = true)]
    public void Ours_ParserDirect()
    {
        _sink = ParseDirect();
    }
}
