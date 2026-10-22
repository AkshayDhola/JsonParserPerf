using System.Reflection;
using Google.Protobuf;
using Google.Protobuf.Reflection;

namespace JsonParserPerf.Protobuf;

public static class ProtobufTypeRegistry
{
    private const string DescriptorPropertyName = "Descriptor";

    private static readonly TypeRegistry Registry = GetRegistryFromAssemblies();

    // Explicit static constructor drops beforefieldinit, so the scan runs once, thread-safely, on first call
    // rather than whenever the JIT chooses: lazy without a Lazy<T>.
    static ProtobufTypeRegistry()
    {
    }

    public static TypeRegistry FromLoadedAssemblies()
    {
        return Registry;
    }

    private static TypeRegistry GetRegistryFromAssemblies()
    {
        var files = new HashSet<FileDescriptor>();
        var protobuf = typeof(IMessage).Assembly;
        var protobufName = protobuf.GetName().Name;

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            // Generated messages implement IMessage, so only Google.Protobuf and assemblies referencing it can hold them.
            // Checking references reads metadata only, far cheaper than loading every type of every assembly.
            if (assembly != protobuf && !ReferencesProtobuf(assembly, protobufName))
            {
                continue;
            }

            foreach (var type in GetTypesSafely(assembly))
            {
                if (type is null || type.IsAbstract || !typeof(IMessage).IsAssignableFrom(type))
                {
                    continue;
                }

                // Generated message classes expose their descriptor as a static property.
                if (type.GetProperty(DescriptorPropertyName, BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                    is MessageDescriptor descriptor)
                {
                    files.Add(descriptor.File);
                }
            }
        }

        return TypeRegistry.FromFiles(files);
    }

    private static bool ReferencesProtobuf(Assembly assembly, string? protobufName)
    {
        if (assembly.IsDynamic)
        {
            return false;
        }

        foreach (var reference in assembly.GetReferencedAssemblies())
        {
            if (reference.Name == protobufName)
            {
                return true;
            }
        }

        return false;
    }

    private static Type?[] GetTypesSafely(Assembly assembly)
    {
        try
        {
            if (assembly.IsDynamic)
            {
                return [];
            }

            return assembly.GetTypes();
        }
        catch (Exception ex) when (ex is ReflectionTypeLoadException or FileNotFoundException)
        {
            return ex switch
            {
                ReflectionTypeLoadException rtl => rtl.Types,
                _ => Type.EmptyTypes
            };
        }
    }
}