using System.Reflection.Metadata;

/// <summary>A folder of the game's program files, each opened when it is first asked for. Two versions can be open side by side.</summary>
internal sealed class ProgramFiles(string folder) : IDisposable
{
    private readonly Dictionary<string, ProgramFile> _open = new();

    /// <summary>The game's version, as the game itself says it.</summary>
    public Version Version => Open("VRage.Core")?.Data.GetAssemblyDefinition().Version ?? throw new FileNotFoundException($"no game in {folder}: it has no VRage.Core.dll");

    /// <summary>A program file by its name without .dll; null where the folder has none of that name (.NET's own).</summary>
    public ProgramFile Open(string name)
    {
        if (!_open.TryGetValue(name, out ProgramFile file))
        {
            string path = Path.Combine(folder, name + ".dll");
            _open[name] = file = File.Exists(path) ? new ProgramFile(path) : null;
        }
        return file;
    }

    /// <summary>The method that a piece of code calls; null where it is in none of these files.</summary>
    public (ProgramFile File, MethodDefinitionHandle Method)? Called(ProgramFile from, EntityHandle handle)
    {
        MetadataReader data = from.Data;
        if (handle.Kind == HandleKind.MethodSpecification)
            handle = data.GetMethodSpecification((MethodSpecificationHandle)handle).Method;
        if (handle.Kind == HandleKind.MethodDefinition)
            return (from, (MethodDefinitionHandle)handle);
        if (handle.Kind != HandleKind.MemberReference)
            return null;
        MemberReference member = data.GetMemberReference((MemberReferenceHandle)handle);
        if (member.GetKind() != MemberReferenceKind.Method)
            return null;
        EntityHandle owner = Names.Owner(data, member.Parent);
        (ProgramFile file, TypeDefinitionHandle? type) = owner.Kind switch
        {
            _ when owner.IsNil => (null, null),
            HandleKind.TypeDefinition => (from, (TypeDefinitionHandle)owner),
            HandleKind.TypeReference => Find(data, (TypeReferenceHandle)owner),
            _ => (null, (TypeDefinitionHandle?)null),
        };
        if (type is not { } found)
            return null;
        string name = data.GetString(member.Name), takes = Names.Signature(data, member);
        foreach (MethodDefinitionHandle one in file.Data.GetTypeDefinition(found).GetMethods())
        {
            MethodDefinition method = file.Data.GetMethodDefinition(one);
            if (file.Data.StringComparer.Equals(method.Name, name) && Names.Signature(file.Data, method) == takes)
                return (file, one);
        }
        return null;
    }

    /// <summary>The same method as another version has it: by its name and what it takes, or by its name alone where only one goes by it.</summary>
    public (ProgramFile File, MethodDefinitionHandle Method)? Same(ProgramFile there, MethodDefinitionHandle handle)
    {
        MethodDefinition method = there.Data.GetMethodDefinition(handle);
        var path = new List<string>();
        TypeDefinition type = there.Data.GetTypeDefinition(method.GetDeclaringType());
        for (; ; type = there.Data.GetTypeDefinition(type.GetDeclaringType()))
        {
            path.Insert(0, there.Data.GetString(type.Name));
            if (type.GetDeclaringType().IsNil)
                break;
        }
        if (Open(there.Name) is not { } file || file.Type(there.Data.GetString(type.Namespace), path) is not { } found)
            return null;
        string name = there.Data.GetString(method.Name), full = Names.Of(there.Data, handle);
        List<MethodDefinitionHandle> named = file.Data.GetTypeDefinition(found).GetMethods().Where(m => file.Data.StringComparer.Equals(file.Data.GetMethodDefinition(m).Name, name)).ToList();
        MethodDefinitionHandle same = named.FirstOrDefault(m => Names.Of(file.Data, m) == full, named.Count == 1 ? named[0] : default);
        return same.IsNil ? null : (file, same);
    }

    private (ProgramFile, TypeDefinitionHandle?) Find(MetadataReader data, TypeReferenceHandle handle)
    {
        var path = new List<string>();
        TypeReference type = data.GetTypeReference(handle);
        for (; ; type = data.GetTypeReference((TypeReferenceHandle)type.ResolutionScope))
        {
            path.Insert(0, data.GetString(type.Name));
            if (type.ResolutionScope.Kind != HandleKind.TypeReference)
                break;
        }
        ProgramFile file = type.ResolutionScope.Kind == HandleKind.AssemblyReference ? Open(data.GetString(data.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope).Name)) : null;
        return (file, file?.Type(data.GetString(type.Namespace), path));
    }

    public void Dispose()
    {
        foreach (ProgramFile file in _open.Values)
            file?.Dispose();
    }
}
