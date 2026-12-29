using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Text.RegularExpressions;

/// <summary>
/// How the game's types and members are written out: by their full names, never by the numbers they go by inside a program file, which are
/// others in every build. A namespace ends in "::", so that it can be left out for reading (<see cref="Short"/>).
/// </summary>
internal sealed class Names : ISignatureTypeProvider<string, object>
{
    private static readonly Names Written = new();

    // What the compiler makes up it numbers by where it stands in its class: lambdas (<Update>b__12_0), what they share
    // (<>c__DisplayClass12_0), local functions (<Step>g__Near|12_1), what an async method keeps (<at>5__2), a kept delegate (<0>__Near).
    private static readonly Regex MadeUp = new(@"(?<=>\w__(?:DisplayClass|AnonymousType|AnonymousDelegate|locals|wrap|Finally)?)\d+(?:_\d+)*|(?<=>g__\w+\|)\d+(?:_\d+)*|(?<=^<)\d+(?=>__)|(?<=>F)[0-9A-F]{64}(?=__)");

    // A local that a lambda uses, or that has to last over an await, is kept in a field of its name: it is a local all the same.
    private static readonly Regex Keeps = new(@"^<>c__DisplayClass|^<.*>d(__\d|`|$)"), Local = new(@"^\w+$|(?<=^<)\w+(?=>5__\d+$)|(?<=^<>3__)\w+$");
    private static readonly Regex Space = new(@"[\w.]+::"), Arity = new(@"`\d+");

    /// <summary>For reading: without the namespaces.</summary>
    public static string Short(string name) => Space.Replace(name, "");

    /// <summary>As one writes it, for a list or a search.</summary>
    public static string Full(string name) => name.Replace("::", ".");

    /// <summary>Any type, field or method, as the code in a program file refers to it.</summary>
    public static string Of(MetadataReader data, EntityHandle handle)
    {
        switch (handle.Kind)
        {
            case HandleKind.TypeDefinition: return Written.GetTypeFromDefinition(data, (TypeDefinitionHandle)handle, 0);
            case HandleKind.TypeReference: return Written.GetTypeFromReference(data, (TypeReferenceHandle)handle, 0);
            case HandleKind.TypeSpecification: return data.GetTypeSpecification((TypeSpecificationHandle)handle).DecodeSignature(Written, null);
            case HandleKind.FieldDefinition:
                FieldDefinition field = data.GetFieldDefinition((FieldDefinitionHandle)handle);
                return Field(data, field.GetDeclaringType(), field.Name, field.DecodeSignature(Written, null));
            case HandleKind.MethodDefinition:
                MethodDefinition method = data.GetMethodDefinition((MethodDefinitionHandle)handle);
                return Member(data, method.GetDeclaringType(), method.Name) + Signature(method.DecodeSignature(Written, null), null);
            case HandleKind.MethodSpecification:
                MethodSpecification made = data.GetMethodSpecification((MethodSpecificationHandle)handle);
                return Called(data, made.Method, made.DecodeSignature(Written, null));
            case HandleKind.MemberReference: return Called(data, handle, null);
            case HandleKind.StandaloneSignature: return "by address" + Signature(data.GetStandaloneSignature((StandaloneSignatureHandle)handle).DecodeMethodSignature(Written, null), null);
            default: return handle.Kind.ToString();
        }
    }

    /// <summary>The types of a method's locals, in their order.</summary>
    public static ImmutableArray<string> Locals(MetadataReader data, StandaloneSignatureHandle handle) =>
        handle.IsNil ? [] : data.GetStandaloneSignature(handle).DecodeLocalSignature(Written, null);

    /// <summary>What a method takes and gives back, to tell those of one name apart.</summary>
    public static string Signature(MetadataReader data, MethodDefinition method) => Signature(method.DecodeSignature(Written, null), null);

    /// <summary>The same, of a method as another one calls it.</summary>
    public static string Signature(MetadataReader data, MemberReference method) => Signature(method.DecodeMethodSignature(Written, null), null);

    /// <summary>The type itself of which something is a member, without what is filled in for its T's.</summary>
    public static EntityHandle Owner(MetadataReader data, EntityHandle type)
    {
        if (type.Kind != HandleKind.TypeSpecification)
            return type;
        BlobReader blob = data.GetBlobReader(data.GetTypeSpecification((TypeSpecificationHandle)type).Signature);
        return blob.ReadSignatureTypeCode() == SignatureTypeCode.GenericTypeInstance && blob.ReadSignatureTypeCode() == SignatureTypeCode.TypeHandle ? blob.ReadTypeHandle() : default;
    }

    private static string Called(MetadataReader data, EntityHandle handle, ImmutableArray<string>? given)
    {
        if (handle.Kind == HandleKind.MethodDefinition)
        {
            MethodDefinition method = data.GetMethodDefinition((MethodDefinitionHandle)handle);
            return Member(data, method.GetDeclaringType(), method.Name) + Signature(method.DecodeSignature(Written, null), given);
        }
        MemberReference member = data.GetMemberReference((MemberReferenceHandle)handle);
        return member.GetKind() == MemberReferenceKind.Field ? Field(data, member.Parent, member.Name, member.DecodeFieldSignature(Written, null))
            : Member(data, member.Parent, member.Name) + Signature(member.DecodeMethodSignature(Written, null), given);
    }

    private static string Signature(MethodSignature<string> of, ImmutableArray<string>? given) =>
        $"{(given is { } types ? $"<{string.Join(", ", types)}>" : of.GenericParameterCount > 0 ? $"`{of.GenericParameterCount}" : "")}({string.Join(", ", of.ParameterTypes)}){(of.ReturnType == "void" ? "" : " : " + of.ReturnType)}";

    private static string Field(MetadataReader data, EntityHandle owner, StringHandle name, string holds)
    {
        string called = data.GetString(name);
        return Owner(data, owner) is { Kind: HandleKind.TypeDefinition } itself && Keeps.IsMatch(data.GetString(data.GetTypeDefinition((TypeDefinitionHandle)itself).Name)) && Local.Match(called) is { Success: true } local
            ? $"{Of(data, owner)}.{Numbering.Of("local ", $"{Of(data, itself)}.{called}", local.Value)} : {holds}"
            : $"{Member(data, owner, name)} : {holds}";
    }

    private static string Member(MetadataReader data, EntityHandle owner, StringHandle name)
    {
        string type = Of(data, owner);
        EntityHandle itself = Owner(data, owner);
        return $"{type}.{Name(data.GetString(name), itself.IsNil ? type : Of(data, itself))}";
    }

    /// <param name="in">What it is in: two closures of a method can each have a lambda of the same name.</param>
    private static string Name(string name, string @in)
    {
        string kind = MadeUp.Replace(name, "");
        return kind == name ? name : Numbering.Of(kind, $"{@in}.{name}");
    }

    private static string Type(string before, string name)
    {
        string[] parts = name.Split('`'); // (how many T's it has)
        return before + Name(parts[0], before) + (parts.Length > 1 ? "`" + parts[1] : "");
    }

    public string GetTypeFromDefinition(MetadataReader data, TypeDefinitionHandle handle, byte kind)
    {
        TypeDefinition type = data.GetTypeDefinition(handle);
        TypeDefinitionHandle outer = type.GetDeclaringType();
        return Type(outer.IsNil ? In(data.GetString(type.Namespace)) : GetTypeFromDefinition(data, outer, 0) + ".", data.GetString(type.Name));
    }

    public string GetTypeFromReference(MetadataReader data, TypeReferenceHandle handle, byte kind)
    {
        TypeReference type = data.GetTypeReference(handle);
        return Type(type.ResolutionScope.Kind == HandleKind.TypeReference ? GetTypeFromReference(data, (TypeReferenceHandle)type.ResolutionScope, 0) + "." : In(data.GetString(type.Namespace)), data.GetString(type.Name));
    }

    private static string In(string space) => space.Length == 0 ? "" : space + "::";

    public string GetTypeFromSpecification(MetadataReader data, object context, TypeSpecificationHandle handle, byte kind) => data.GetTypeSpecification(handle).DecodeSignature(this, context);
    public string GetGenericInstantiation(string type, ImmutableArray<string> given) => $"{Arity.Replace(type, "")}<{string.Join(", ", given)}>";
    public string GetGenericTypeParameter(object context, int index) => $"!{index}";
    public string GetGenericMethodParameter(object context, int index) => $"!!{index}";
    public string GetArrayType(string type, ArrayShape shape) => $"{type}[{new string(',', shape.Rank - 1)}]";
    public string GetSZArrayType(string type) => type + "[]";
    public string GetByReferenceType(string type) => "ref " + type;
    public string GetPointerType(string type) => type + "*";
    public string GetPinnedType(string type) => "pinned " + type;
    public string GetModifiedType(string modifier, string type, bool required) => type;
    public string GetFunctionPointerType(MethodSignature<string> signature) => "delegate*" + Signature(signature, null);

    public string GetPrimitiveType(PrimitiveTypeCode type) => type switch
    {
        PrimitiveTypeCode.Boolean => "bool",
        PrimitiveTypeCode.Int16 => "short",
        PrimitiveTypeCode.UInt16 => "ushort",
        PrimitiveTypeCode.Int32 => "int",
        PrimitiveTypeCode.UInt32 => "uint",
        PrimitiveTypeCode.Int64 => "long",
        PrimitiveTypeCode.UInt64 => "ulong",
        PrimitiveTypeCode.Single => "float",
        PrimitiveTypeCode.IntPtr => "nint",
        PrimitiveTypeCode.UIntPtr => "nuint",
        _ => type.ToString().ToLowerInvariant(),
    };
}
