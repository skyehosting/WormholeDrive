using System.Collections;
using System.Reflection;
using HarmonyLib;

/// <summary>
/// The game's methods that the plugin hooks, needs or calls by name, each with what of ours does. The plugin itself is asked, so there is
/// no list to keep up. (A name that is only looked up as it is used, inside a method of ours, isn't seen.)
/// </summary>
internal sealed class UsedMethods(Assembly plugin)
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
    private static readonly List<(object Feature, MemberInfo Member)> Needed = [];
    private readonly Type _features = plugin.GetType("SE2Core.Feature", true)!;
    private readonly Harmony _harmony = new("wormholedrive.patchcheck.used");
    private readonly Dictionary<(Module, int), (MethodBase Method, List<string> By)> _found = new();
    private readonly List<string> _missed = [];
    private readonly Lazy<Type[]> _gameTypes = new(() => [.. AppDomain.CurrentDomain.GetAssemblies().Where(IsGame).SelectMany(Types)]);

    /// <summary>What couldn't be asked, in words: a class of ours that no longer starts on this version of the game.</summary>
    public IReadOnlyList<string> Missed => _missed;

    /// <summary>Hears what each feature needs by name. To be called before they are declared: they don't keep it.</summary>
    public void Listen()
    {
        foreach (MethodInfo need in _features.GetMethods(All).Where(m => m.Name is "NeedMethod" or "NeedProperty" && m.GetParameters()[0].ParameterType == typeof(Type)))
            _harmony.Patch(need, postfix: new HarmonyMethod(typeof(UsedMethods), nameof(AfterNeed)));
    }

    private static void AfterNeed(object __instance, MemberInfo __result)
    {
        if (__result != null)
            Needed.Add((__instance, __result));
    }

    /// <summary>All of them, once the features are declared.</summary>
    public IReadOnlyCollection<(MethodBase Method, List<string> By)> Find()
    {
        foreach (object feature in (IEnumerable)_features.GetField("Defined", All)!.GetValue(null)!)
            foreach (object spec in (IEnumerable)_features.GetField("_specs", All)!.GetValue(feature)!)
                foreach (MethodBase target in (IEnumerable)Of(spec, "Targets"))
                    if (Of(spec, "PatchMethod") is MethodInfo hook)
                        Add(target, $"{Ours(hook)} runs {(Of(spec, "Kind").ToString() == "Prefix" ? "before" : "after")} it, for \"{Of(feature, "Name")}\"");
        foreach ((object feature, MemberInfo member) in Needed)
            Add(member, $"\"{Of(feature, "Name")}\" needs it");
        foreach (Type type in Types(plugin).Where(t => !t.ContainsGenericParameters))
            try
            {
                Kept(type);
            }
            catch (Exception ex)
            {
                _missed.Add($"What {type.Name} calls by name couldn't be told: {ex.GetBaseException().Message}");
            }
        return _found.Values;
    }

    private void Kept(Type type)
    {
        if (type.FullName == "WormholeDrive.Game.Effects.WormholeShaders") // the one hook that no feature declares: the renderer's list of shaders
        {
            type.GetMethod("Install", All)!.Invoke(null, [_harmony]);
            foreach (MethodBase target in _harmony.GetPatchedMethods().ToList())
                foreach (Patch hook in Harmony.GetPatchInfo(target).Postfixes)
                    Add(target, $"{Ours(hook.PatchMethod)} runs after it");
        }
        foreach (FieldInfo kept in type.GetFields(All).Where(f => f is { IsStatic: true, IsInitOnly: true }))
            if (new[] { typeof(MethodBase), typeof(PropertyInfo), typeof(Delegate) }.Any(t => t.IsAssignableFrom(kept.FieldType)))
                Add(kept.GetValue(null) is Delegate call ? call.Method : kept.GetValue(null) as MemberInfo, $"{Ours(kept)} calls it by name");
    }

    private void Add(MemberInfo member, string by)
    {
        // (A property is what reads it and what sets it.)
        foreach (MethodBase method in (member is PropertyInfo property ? property.GetAccessors(true) : member is MethodBase one ? [one] : (MethodBase[])[]).SelectMany(m => m.IsAbstract ? Doing((MethodInfo)m) : [m]))
            if (IsGame(method.DeclaringType?.Assembly))
            {
                if (!_found.TryGetValue((method.Module, method.MetadataToken), out var found))
                    _found[(method.Module, method.MetadataToken)] = found = (method, []);
                if (!found.By.Contains(by))
                    found.By.Add(by);
            }
    }

    /// <summary>What a method only promises (an abstract one, or an interface's) is done by those who keep the promise: theirs is the code that runs.</summary>
    private IEnumerable<MethodBase> Doing(MethodInfo promised)
    {
        Type owner = promised.DeclaringType!;
        foreach (Type type in _gameTypes.Value.Where(t => t != owner && owner.IsAssignableFrom(t) && t is { IsInterface: false, ContainsGenericParameters: false }))
        {
            MethodInfo does = owner.IsInterface
                ? type.GetInterfaceMap(owner) is var map ? map.TargetMethods[Array.IndexOf(map.InterfaceMethods, promised)] : null
                : type.GetMethods(All).FirstOrDefault(m => m.GetBaseDefinition() == promised.GetBaseDefinition());
            if (does is { IsAbstract: false })
                yield return does;
        }
    }

    private static object Of(object owner, string property) => owner.GetType().GetProperty(property)!.GetValue(owner)!;

    private static string Ours(MemberInfo member) => $"{member.DeclaringType?.Name}.{member.Name}";

    private static bool IsGame(Assembly assembly) => assembly?.GetName().Name is { } name && (name.StartsWith("VRage") || name.StartsWith("Game2") || name == "SpaceEngineers2");

    private static IEnumerable<Type> Types(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t != null);
        }
    }
}
