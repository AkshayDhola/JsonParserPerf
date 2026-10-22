# JsonParserPerf

A fast protobuf JSON parser for `System.Text.Json`. It reads the same JSON that Google's `JsonParser` reads, but runs 2.5–3x faster and allocates less memory.

## Usage

```bash
dotnet add package JsonParserPerf
```

```csharp
var options = new JsonSerializerOptions().AddProtobuf(registry); // registry is optional
var message = JsonSerializer.Deserialize<MyMessage>(json, options);
```

## Projects

- `JsonParserPerf`: the parser library (targets net8.0 and net10.0)
- `JsonParserPerf.ProtobufDataModels`: `.proto` test models
- `JsonParserPerf.Tests`: unit tests and parity tests against Google's parser
- `JsonParserPerf.Benchmarks`: BenchmarkDotNet benchmarks

## Run

```bash
dotnet test
dotnet run -c Release --project JsonParserPerf.Benchmarks -f net10.0 -- --filter '*'
```

## Benchmarks

Intel Core i7-8665U, Arch Linux, `performance` power profile, BenchmarkDotNet 0.15.8 (1 launch, 3 warmup, 10 iterations).

**500 customers: our parser vs Google `JsonParser`**

| Parser             | Runtime | Mean     | Ratio | Allocated |
|--------------------|---------|---------:|------:|----------:|
| Google JsonParser  | .NET 10 | 1,049 μs |  1.00 |    781 KB |
| **Ours**           | .NET 10 | 399.5 μs |  0.38 |    198 KB |
| Google JsonParser  | .NET 8  | 1,240 μs |  1.00 |    781 KB |
| **Ours**           | .NET 8  | 498.9 μs |  0.40 |    198 KB |

**Large model deserialization (200 items): JSON vs binary protobuf**

| Parser             | Runtime | Mean      | Ratio | Allocated |
|--------------------|---------|----------:|------:|----------:|
| Binary `ParseFrom` | .NET 10 |  1.94 ms  |  1.00 |   2.43 MB |
| **Ours (JSON)**    | .NET 10 |  3.35 ms  |  1.73 |   2.36 MB |
| Google (JSON)      | .NET 10 | 10.36 ms  |  5.35 |   6.22 MB |
| Binary `ParseFrom` | .NET 8  |  2.30 ms  |  1.00 |   2.43 MB |
| **Ours (JSON)**    | .NET 8  |  4.34 ms  |  1.88 |   2.92 MB |
| Google (JSON)      | .NET 8  | 11.99 ms  |  5.21 |   6.24 MB |

**Summary**

- Our parser is 2.5–3.1x faster than Google `JsonParser` and allocates 53–75% less memory.
- On .NET 10, our JSON parser allocates slightly less memory than binary protobuf.
- .NET 10 is 14–23% faster than .NET 8 across all parsers.
