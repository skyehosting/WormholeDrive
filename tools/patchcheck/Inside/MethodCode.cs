using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

/// <summary>
/// The code of one method in a program file, made readable. What differs from build to build without meaning is left out: where things
/// stand in the file, how short an instruction could be written, line numbers, and the numbers in names the compiler makes up.
/// </summary>
/// <param name="part">Told of each piece the compiler has split off the method: what it is called here, and where it is.</param>
internal sealed class MethodCode(ProgramFiles game, ProgramFile file, MethodDefinitionHandle handle, Action<string, MethodDefinitionHandle> part)
{
    private static readonly Dictionary<int, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (OpCode)f.GetValue(null)!).ToDictionary(c => c.Value & 0xFFFF);
    private static readonly Regex Within = new(@"^(ldarg|ldloc|stloc|ldc\.i4)\.(m?\d)$"); // (ldarg.0, ldc.i4.m1: what it is with is in its name)
    private static readonly Regex SplitOff = new(@">[bg]__|>m__Finally");
    private static readonly Regex Innermost = new(@"(?:[^+,\\]|\\.)+(?=,|$)"); // (of Space.Outer+<Go>d__12, File: a \ stands before a + or , that belongs to the name)
    private static readonly JsonSerializerOptions Words = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // What the compiler fills in for a call by where it stands: it changes with every edit above it in the same file.
    private static readonly Dictionary<string, string> FilledIn = new()
    {
        ["CallerLineNumberAttribute"] = "(the line it is on)",
        ["CallerFilePathAttribute"] = "(the file it is in)",
        ["CallerArgumentExpressionAttribute"] = "(the words of the argument)",
    };

    private readonly MetadataReader _data = file.Data;
    private readonly MethodDefinition _method = file.Data.GetMethodDefinition(handle);
    private readonly List<(int At, Step Step)> _steps = [];
    private readonly HashSet<int> _places = [];
    private ImmutableArray<string> _locals;
    private Dictionary<int, string> _takes = new();

    public void AddTo(List<Step> steps)
    {
        if (file.Body(_method) is not { } body)
        {
            steps.Add(new Step("nothing", "it has no code of its own"));
            return;
        }
        _locals = Names.Locals(_data, body.LocalSignature);
        int own = (_method.Attributes & MethodAttributes.Static) == 0 ? 1 : 0;
        _takes = _method.GetParameters().Select(_data.GetParameter).Where(p => p.SequenceNumber > 0).ToDictionary(p => p.SequenceNumber - 1 + own, p => _data.GetString(p.Name));
        if (own > 0)
            _takes[0] = "this";
        BlobReader code = body.GetILReader();
        while (code.RemainingBytes > 0)
        {
            int at = code.Offset, first = code.ReadByte();
            OpCode does = Codes[first == 0xFE ? 0xFE00 | code.ReadByte() : first];
            _steps.Add((at, Read(does, ref code)));
        }
        Weave(body, steps);
        Continuation();
    }

    private Step Read(OpCode code, ref BlobReader from)
    {
        string does = code.Name!.EndsWith(".s") ? code.Name[..^2] : code.Name;
        switch (code.OperandType)
        {
            case OperandType.InlineNone:
                return Within.Match(does) is not { Success: true } m ? new Step(does)
                    : m.Groups[1].Value == "ldc.i4" ? new Step("ldc.i4", m.Groups[2].Value.Replace('m', '-')) : Variable(m.Groups[1].Value, int.Parse(m.Groups[2].Value));
            case OperandType.ShortInlineVar: return Variable(does, from.ReadByte());
            case OperandType.InlineVar: return Variable(does, from.ReadUInt16());
            case OperandType.ShortInlineI: return new Step(does, Number(does == "ldc.i4" ? from.ReadSByte() : from.ReadByte()));
            case OperandType.InlineI: return new Step(does, Number(from.ReadInt32()));
            case OperandType.InlineI8: return new Step(does, Number(from.ReadInt64()));
            case OperandType.ShortInlineR: return new Step(does, Number(from.ReadSingle()));
            case OperandType.InlineR: return new Step(does, Number(from.ReadDouble()));
            case OperandType.InlineString:
                string words = JsonSerializer.Serialize(_data.GetUserString(MetadataTokens.UserStringHandle(from.ReadInt32() & 0xFFFFFF)), Words);
                return new Step(does, words, words);
            case OperandType.ShortInlineBrTarget: return new Step(does, Place(from.ReadSByte() + from.Offset));
            case OperandType.InlineBrTarget: return new Step(does, Place(from.ReadInt32() + from.Offset));
            case OperandType.InlineSwitch:
                int[] far = new int[from.ReadInt32()];
                for (int i = 0; i < far.Length; i++)
                    far[i] = from.ReadInt32();
                int after = from.Offset;
                return new Step(does, string.Join(", ", far.Select(f => Place(f + after))));
            default: return Named(does, MetadataTokens.EntityHandle(from.ReadInt32()));
        }
    }

    /// <summary>The same on every PC, whatever its language.</summary>
    private static string Number(IFormattable number) => number.ToString(null, CultureInfo.InvariantCulture);

    private Step Variable(string does, int index) => does.Contains("arg") ? new Step(does, $"{index}", _takes.GetValueOrDefault(index)) : new Step(does, $"{Numbering.Of("local ", $"{MetadataTokens.GetRowNumber(handle)} {index}")} : {_locals[index]}");

    private string Place(int at)
    {
        _places.Add(at);
        return Numbering.Of("L", $"{MetadataTokens.GetRowNumber(handle)} {at}");
    }

    /// <summary>An instruction with a type, a field or a method.</summary>
    private Step Named(string does, EntityHandle with)
    {
        if (with.Kind == HandleKind.FieldDefinition && file.Held(_data.GetFieldDefinition((FieldDefinitionHandle)with)) is { } held)
            return new Step(does, $"{held.Length} bytes: {Convert.ToHexString(held)}");
        string name = Names.Of(_data, with);
        if (game.Called(file, with) is var (there, method))
        {
            if (there == file && SplitOff.IsMatch(_data.GetString(_data.GetMethodDefinition(method).Name)))
                part(name, method);
            LeaveOut(there.Data, there.Data.GetMethodDefinition(method));
        }
        return new Step(does, name);
    }

    /// <summary>What the compiler filled in for a call that comes now: it stands right before it, with no more than plain values after it.</summary>
    private void LeaveOut(MetadataReader data, MethodDefinition called)
    {
        string[] filled = called.GetParameters().Select(data.GetParameter).Where(p => p.SequenceNumber > 0).OrderByDescending(p => p.SequenceNumber)
            .Select(p => p.GetCustomAttributes().Select(a => FilledIn.GetValueOrDefault(Attribute(data, a))).FirstOrDefault(f => f != null)).ToArray();
        for (int i = 0; i < filled.Length && i < _steps.Count && _steps[^(i + 1)] is var (at, given) && given.Does is "ldstr" or "ldnull" or "ldarg" or "ldloc" or "ldc.i4" or "ldc.i8" or "ldc.r4" or "ldc.r8"; i++)
            if (filled[i] != null)
                _steps[^(i + 1)] = (at, new Step(given.Does, filled[i]));
    }

    private static string Attribute(MetadataReader data, CustomAttributeHandle handle)
    {
        EntityHandle made = data.GetCustomAttribute(handle).Constructor;
        EntityHandle type = made.Kind == HandleKind.MemberReference ? data.GetMemberReference((MemberReferenceHandle)made).Parent : data.GetMethodDefinition((MethodDefinitionHandle)made).GetDeclaringType();
        return type.Kind switch
        {
            HandleKind.TypeReference => data.GetString(data.GetTypeReference((TypeReferenceHandle)type).Name),
            HandleKind.TypeDefinition => data.GetString(data.GetTypeDefinition((TypeDefinitionHandle)type).Name),
            _ => "",
        };
    }

    /// <summary>What an async or iterator method does is in a type the compiler made for it: the method itself only starts that.</summary>
    private void Continuation()
    {
        foreach (CustomAttributeHandle one in _method.GetCustomAttributes())
            if (Attribute(_data, one).EndsWith("StateMachineAttribute"))
            {
                BlobReader value = _data.GetBlobReader(_data.GetCustomAttribute(one).Value);
                value.ReadUInt16();
                string name = Innermost.Match(value.ReadSerializedString()!).Value.Replace("\\", "");
                foreach (TypeDefinitionHandle type in _data.GetTypeDefinition(_method.GetDeclaringType()).GetNestedTypes())
                    if (_data.StringComparer.Equals(_data.GetTypeDefinition(type).Name, name))
                        foreach (MethodDefinitionHandle next in _data.GetTypeDefinition(type).GetMethods())
                            if (_data.StringComparer.Equals(_data.GetMethodDefinition(next).Name, "MoveNext"))
                                part(Names.Of(_data, next), next);
            }
    }

    /// <summary>Puts in between where the code jumps to, and what is tried, caught and done at last.</summary>
    private void Weave(MethodBodyBlock body, List<Step> steps)
    {
        ILookup<int, Step> ends = body.ExceptionRegions.ToLookup(r => r.HandlerOffset + r.HandlerLength, _ => new Step("end"));
        ILookup<int, Step> starts = body.ExceptionRegions.Reverse().DistinctBy(r => (r.TryOffset, r.TryLength)).Select(r => (At: r.TryOffset, Step: new Step("try")))
            .Concat(body.ExceptionRegions.Where(r => r.Kind == ExceptionRegionKind.Filter).Select(r => (At: r.FilterOffset, Step: new Step("filter"))))
            .Concat(body.ExceptionRegions.Select(r => (At: r.HandlerOffset, Step: r.Kind == ExceptionRegionKind.Catch ? new Step("catch", Names.Of(_data, r.CatchType)) : new Step(r.Kind == ExceptionRegionKind.Filter ? "catch" : r.Kind.ToString().ToLowerInvariant()))))
            .ToLookup(s => s.At, s => s.Step);
        foreach ((int at, Step step) in _steps.Append((body.GetILReader().Length, new Step("nop"))))
        {
            steps.AddRange(ends[at]);
            if (_places.Contains(at))
                steps.Add(new Step(Place(at) + ":"));
            steps.AddRange(starts[at]);
            if (step.Does != "nop")
                steps.Add(step);
        }
    }
}
