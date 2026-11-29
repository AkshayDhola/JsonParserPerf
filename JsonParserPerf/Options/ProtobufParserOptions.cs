using Google.Protobuf.Reflection;
using JsonParserPerf.Protobuf;
using JsonParserPerf.Protobuf.Deserialization.WellKnown;

namespace JsonParserPerf.Options;

public sealed class ProtobufParserOptions
{
    public const int DefaultRecursionLimit = 100;
    public static ProtobufParserOptions Default { get; } = new();
    
    public int RecursionLimit { get; }
    
    private readonly TypeRegistry? _typeRegistry;
    public TypeRegistry TypeRegistry => _typeRegistry ?? ProtobufTypeRegistry.FromLoadedAssemblies();

    // Any type URLs this options' registry resolved.
    internal AnyTypeCache AnyTypes { get; } = new();
    
    public ProtobufParserOptions(
        TypeRegistry typeRegistry,
        int recursionLimit = DefaultRecursionLimit)
    {
        ArgumentNullException.ThrowIfNull(typeRegistry);
        ArgumentOutOfRangeException.ThrowIfLessThan(recursionLimit, 1);

        _typeRegistry = typeRegistry;
        RecursionLimit = recursionLimit;
    }
    
    private ProtobufParserOptions()
    {
        RecursionLimit = DefaultRecursionLimit;
    }
}