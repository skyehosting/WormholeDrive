using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

/// <summary>One of the game's program files, read as a file. Nothing in it is loaded or run.</summary>
internal sealed class ProgramFile : IDisposable
{
    private readonly PEReader _file;
    private readonly Lazy<Dictionary<(string Space, string Name), TypeDefinitionHandle>> _types;

    public ProgramFile(string path)
    {
        Name = Path.GetFileNameWithoutExtension(path);
        _file = new PEReader(File.OpenRead(path));
        Data = _file.GetMetadataReader();
        _types = new(() => Data.TypeDefinitions.Select(h => (Handle: h, Type: Data.GetTypeDefinition(h))).Where(t => t.Type.GetDeclaringType().IsNil)
            .ToDictionary(t => (Data.GetString(t.Type.Namespace), Data.GetString(t.Type.Name)), t => t.Handle));
    }

    public string Name { get; }
    public MetadataReader Data { get; }

    /// <summary>The code of a method; null where it has none of its own (abstract, or outside .NET).</summary>
    public MethodBodyBlock Body(MethodDefinition method) => method.RelativeVirtualAddress == 0 ? null : _file.GetMethodBody(method.RelativeVirtualAddress);

    /// <summary>What a field holds from the start (the numbers of an array written out in the code); null where it holds nothing yet.</summary>
    public byte[] Held(FieldDefinition field)
    {
        int at = field.GetRelativeVirtualAddress();
        if (at == 0)
            return null;
        BlobReader type = Data.GetBlobReader(field.Signature);
        type.ReadSignatureHeader();
        int size = type.ReadSignatureTypeCode() switch
        {
            SignatureTypeCode.TypeHandle when type.ReadTypeHandle() is { Kind: HandleKind.TypeDefinition } made => Data.GetTypeDefinition((TypeDefinitionHandle)made).GetLayout().Size,
            SignatureTypeCode.Byte or SignatureTypeCode.SByte or SignatureTypeCode.Boolean => 1,
            SignatureTypeCode.Int16 or SignatureTypeCode.UInt16 or SignatureTypeCode.Char => 2,
            SignatureTypeCode.Int32 or SignatureTypeCode.UInt32 or SignatureTypeCode.Single => 4,
            _ => 8,
        };
        return _file.GetSectionData(at).GetReader(0, size).ReadBytes(size);
    }

    /// <summary>A type by its name, those it is nested in first; null where there is none.</summary>
    public TypeDefinitionHandle? Type(string space, IReadOnlyList<string> path)
    {
        if (!_types.Value.TryGetValue((space, path[0]), out TypeDefinitionHandle type))
            return null;
        foreach (string name in path.Skip(1))
        {
            type = Data.GetTypeDefinition(type).GetNestedTypes().FirstOrDefault(n => Data.StringComparer.Equals(Data.GetTypeDefinition(n).Name, name));
            if (type.IsNil)
                return null;
        }
        return type;
    }

    public void Dispose() => _file.Dispose();
}
