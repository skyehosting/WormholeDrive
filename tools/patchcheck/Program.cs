// Offline check, no game started: loads the game's DLLs and WormholeDrive, checks every hook and every game member the
// plugin's code uses against this game build, then applies the hooks for real in this process.
//   dotnet run -c Release --project tools\patchcheck -- "<Game2 folder>" "<full path>\bin\Release\WormholeDrive.dll"
// It also says whether Keen changed what is inside the game's methods we use, since the version we last looked at (Inside\, known\).
// With one of these behind it, it only does that:
//   --show "<older Game2 folder>" [name]    what changed, side by side
//   --write                                 this version is written down as looked at
using System.Reflection;
using System.Runtime.Loader;
using HarmonyLib;

string game = args[0], plugin = args[1];
AssemblyLoadContext.Default.Resolving += (ctx, name) =>
{
    foreach (string dir in new[] { game, Path.GetDirectoryName(plugin)! })
    {
        string p = Path.Combine(dir, name.Name + ".dll");
        if (File.Exists(p)) return ctx.LoadFromAssemblyPath(p);
    }
    return null;
};
return Check.Run(game, plugin, args[2..]);

static class Check
{
    /// <summary>The mod's own code compiles ahead of the first trip (FirstRun), on a server without touching the player's half.</summary>
    private static int AheadOfTime(Assembly asm)
    {
        MethodInfo compile = asm.GetType("WormholeDrive.Game.FirstRun", true)!.GetMethod("Compile", BindingFlags.NonPublic | BindingFlags.Static)!;
        int bad = 0;
        foreach ((string who, string[] parts) in new[]
                 {
                     ("server", new[] { "WormholeDrive.Rules", "WormholeDrive.Game.Server", "WormholeDrive.Game.Network" }),
                     ("player", new[] { "WormholeDrive.Rules", "WormholeDrive.Game.Client", "WormholeDrive.Game.Effects" }),
                 })
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var (ready, left) = ((int, int))compile.Invoke(null, [parts])!;
            Console.WriteLine($"AHEAD|{who}|{ready} methods compiled, {left} left, {clock.ElapsedMilliseconds} ms");
            if (ready < 300 || left > ready / 50) { Console.WriteLine("FAIL|too little of the mod can be compiled ahead"); bad++; }
        }
        return bad;
    }

    /// <summary>
    /// A plugin loader that brings us in after the renderer has started, before the game's type index is ready, with none of our
    /// folders: the shader has to get into the renderer's list all the same. (Where it didn't, wormholes were huge yellow discs.)
    /// </summary>
    private static int LateShader(Assembly asm)
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        string data = Path.Combine(Path.GetTempPath(), "wormhole-patchcheck");
        try
        {
            if (Directory.Exists(data)) Directory.Delete(data, true);
            Directory.CreateDirectory(data);
            Type paths = asm.GetType("WormholeDrive.Game.PluginPaths", true)!, shaders = asm.GetType("WormholeDrive.Game.Effects.WormholeShaders", true)!;
            paths.GetProperty("Home", all)!.SetValue(null, Path.Combine(data, "nothing here"));
            paths.GetProperty("Data", all)!.SetValue(null, data);
            Assembly render = AssemblyLoadContext.Default.LoadFromAssemblyName(new AssemblyName("VRage.Render12"));
            Type managers = render.GetType("Keen.VRage.Render12.Resources.Shaders.ShaderFileReaderManager", true)!, core = render.GetType("Keen.VRage.Render12.Core.CoreSystems", true)!;
            object manager = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(managers);
            FieldInfo list = managers.GetField("_fileReadersByGuid", all)!;
            list.SetValue(manager, Activator.CreateInstance(list.FieldType));
            if (core.GetField("ShaderFileReaders", all)?.FieldType != managers)
            {
                Console.WriteLine("FAIL|late shader|the renderer keeps its list of shaders somewhere else now (CoreSystems.ShaderFileReaders)");
                return 1;
            }
            shaders.GetMethod("AddTo", all)!.Invoke(null, [manager]); // (the renderer itself can't be started here)
            bool available = (bool)shaders.GetProperty("Available", all)!.GetValue(null)!;
            Type handles = managers.GetMethod("Exists", all)!.GetParameters()[0].ParameterType;
            object ours = Activator.CreateInstance(handles, shaders.GetField("Project", all)!.GetValue(null), shaders.GetField("Pixel", all)!.GetValue(null))!;
            bool found = (bool)managers.GetMethod("Exists", all)!.Invoke(manager, [ours])!;
            long size = 0;
            if (found)
                using (var reader = (StreamReader)managers.GetMethod("CreateStreamReader", all)!.Invoke(manager, [ours])!)
                    size = reader.ReadToEnd().Length;
            Console.WriteLine($"LATE SHADER|available={available}|the renderer finds it={found}|{size} characters|{shaders.GetProperty("Why", all)!.GetValue(null) ?? "no complaint"}");
            if (available && found && size > 50_000) return 0;
            Console.WriteLine("FAIL|the wormhole shader isn't added to a renderer that has already started");
            return 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FAIL|late shader|{(ex as TargetInvocationException)?.InnerException ?? ex}");
            return 1;
        }
    }

    public static int Run(string game, string plugin, string[] ask)
    {
        Assembly asm = AssemblyLoadContext.Default.LoadFromAssemblyPath(plugin);
        var used = new UsedMethods(asm);
        used.Listen();
        foreach (string name in new[] { "SpaceEngineers2", "Game2.Simulation", "Game2.Client", "Game2.Game" })
            Assembly.LoadFrom(Path.Combine(game, name + ".dll"));
        Type compat = asm.GetType("SE2Core.Compat", true)!;
        string report = (string)compat.GetMethod("RunOffline", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, null)!;
        if (ask.Length > 0)
            return Ask(game, used, ask);
        Console.Write(report);
        int bad = report.Split('\n').Count(l => l.StartsWith("OFF|") || l.StartsWith("WARN|") || l.StartsWith("NOFEATURES"));

        // Now patch for real: Harmony must be able to rewrite each target on this build.
        Type feature = asm.GetType("SE2Core.Feature", true)!;
        feature.GetProperty("Offline", BindingFlags.Public | BindingFlags.Static)!.SetValue(null, false);
        // As if the block content loaded, which this check doesn't do: the server feature waits for it in the game.
        asm.GetType("WormholeDrive.Game.PluginPaths", true)!.GetProperty("ContentAdded", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, true);
        var harmony = new Harmony("wormholedrive.patchcheck");
        try
        {
            feature.GetMethod("InstallAll", BindingFlags.Public | BindingFlags.Static)!.Invoke(null, new object[] { harmony });
        }
        catch (TargetInvocationException ex)
        {
            Console.WriteLine($"FAIL|install|{ex.InnerException}");
            bad++;
        }
        var defined = (System.Collections.IEnumerable)feature.GetField("Defined", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
        foreach (object f in defined)
        {
            var applied = (System.Collections.IEnumerable)feature.GetField("_applied", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(f)!;
            Console.WriteLine($"HOOKS|{feature.GetProperty("Name")!.GetValue(f)}|on={feature.GetProperty("On")!.GetValue(f)}|{string.Join(", ", applied.Cast<object>())}|{feature.GetProperty("OffReason")?.GetValue(f)}");
        }
        foreach (MethodBase patched in harmony.GetPatchedMethods())
            Console.WriteLine($"PATCHED|{patched.DeclaringType?.FullName}.{patched.Name}");
        int count = harmony.GetPatchedMethods().Count();
        if (count < 6) { Console.WriteLine($"FAIL|only {count} of 6 hooks applied"); bad++; }
        bad += HotbarLookup(game, asm) + HalfShading.Check(asm, harmony) + CallerSensitive(harmony) + LateShader(asm) + AheadOfTime(asm) + GpsStore.Check(game, plugin);
        Insides(game, used);
        Console.WriteLine(bad == 0 ? "ALL CHECKS PASSED" : $"{bad} PROBLEM(S)");
        return bad;
    }

    /// <summary>What Keen changed inside the methods we use: a warning at most, so nothing that goes wrong here counts either.</summary>
    private static void Insides(string game, UsedMethods used)
    {
        try
        {
            using var inside = new InsideCheck(game, KnownFolder(), used.Find());
            foreach (string missed in used.Missed)
                Console.WriteLine($"INSIDE|{missed}");
            inside.Compare(line => Console.WriteLine($"INSIDE|{line}"));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"INSIDE|What is inside the game's methods couldn't be looked at: {ex.Message}");
        }
    }

    private static int Ask(string game, UsedMethods used, string[] ask)
    {
        using var inside = new InsideCheck(game, KnownFolder(), used.Find());
        try
        {
            switch (ask)
            {
                case ["--write"]:
                    inside.Write(Console.WriteLine);
                    return 0;
                case ["--show", _] or ["--show", _, _]:
                    inside.Show(ask[1], ask.ElementAtOrDefault(2), Console.Out);
                    return 0;
                default:
                    Console.WriteLine("only --show \"<older Game2 folder>\" [part of a method's name], or --write");
                    return 2;
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or BadImageFormatException) // (a folder that isn't the game's, a damaged file)
        {
            Console.WriteLine(ex.Message);
            return 2;
        }
    }

    /// <summary>known\ next to this program's source, whichever folder it was started from.</summary>
    private static string KnownFolder()
    {
        for (DirectoryInfo at = new(AppContext.BaseDirectory); at != null; at = at.Parent)
            if (File.Exists(Path.Combine(at.FullName, "patchcheck.csproj")))
                return Path.Combine(at.FullName, "known");
        throw new DirectoryNotFoundException($"the source of this check isn't above {AppContext.BaseDirectory}");
    }

    /// <summary>With our hooks in place the game must still find the panel of every block, its own and ours, by name.</summary>
    static int HotbarLookup(string game, Assembly plugin)
    {
        Assembly simulation = Assembly.LoadFrom(Path.Combine(game, "Game2.Simulation.dll"));
        Type panel = simulation.GetType("Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel.BlockDetails.BlockDetailModel", true)!;
        var find = simulation.GetType("Keen.Game2.Simulation.WorldObjects.CubeBlocks.Toolbar.BlockToolbarServerComponent", true)!
            .GetMethod("TryGetDetailModelType")!.CreateDelegate<Func<string, Type>>();
        var panels = new[] { simulation, plugin }.SelectMany(a => a.GetTypes()).Where(t => panel.IsAssignableFrom(t) && !t.IsGenericType).ToList();
        var lost = panels.Where(t => find(t.FullName!) != t).ToList();
        foreach (Type t in lost) Console.WriteLine($"FAIL|hotbar can't find {t.FullName}");
        bool sane = find("Keen.Nothing") == null && find("System.String") == null && panels.Count(t => t.Assembly == plugin) == 2 && panels.Count > 20;
        Console.WriteLine($"HOTBAR|{panels.Count - lost.Count} of {panels.Count} panels found|unknown names refused={sane}");
        return lost.Count + (sane ? 0 : 1) + EditActions(simulation, plugin, panels);
    }

    /// <summary>The game's Edit Actions window: makes each action from its button or setting, then reads that back by name. Save fails when it is lost.</summary>
    static int EditActions(Assembly simulation, Assembly plugin, List<Type> panels)
    {
        const string actions = "Keen.Game2.Simulation.GameSystems.Toolbars.Actions.DetailModel";
        Type rules = simulation.GetTypes().Single(t => t.Name == "BlockDetailProviderIndexer");
        static object Default(Type t) => t == typeof(string) ? "" : t.IsValueType ? Activator.CreateInstance(t) : System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(t);
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        bool May(string rule, MemberInfo m) => (bool)rules.GetMethod(rule, all)!.Invoke(null, new object[] { m })!;
        int made = 0, lost = 0;
        var ours = new List<string>();
        foreach (Type panel in panels)
            foreach (MemberInfo m in panel.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                string kind = m is MethodInfo b && !b.IsSpecialName && May("IsButtonEligible", b) ? "Button" : m is PropertyInfo p && May("IsPropertyEligible", p) ? (p.PropertyType == typeof(bool) ? "Toggle" : "Set") : null;
                if (kind == null) continue;
                Type type = simulation.GetType(actions + kind + "ToolbarAction", true)!;
                object action = type.GetConstructors().First(c => c.GetParameters() is { Length: > 0 } a && a[0].ParameterType.IsInstanceOfType(m))
                    .Invoke(kind == "Set" ? new object[] { m, Default(((PropertyInfo)m).PropertyType) } : new object[] { m });
                object back = type.GetProperty(kind == "Button" ? "Method" : "Property", all)!.GetValue(action);
                made++;
                if (back == null) { lost++; Console.WriteLine($"FAIL|action {panel.Name}.{m.Name} is lost"); }
                else if (panel.Assembly == plugin) ours.Add($"{kind} {m.Name}{(type.GetProperty("Label")!.GetValue(action) == null ? " (no label)" : "")}");
            }
        Console.WriteLine($"ACTIONS|{made - lost} of {made} keep their setting|ours: {string.Join(", ", ours)}");
        return lost + (ours.Any(o => o == "Button Open") && ours.Any(o => o == "Button ChargeNow") ? 0 : 1);
    }

    /// <summary>
    /// Some .NET calls answer by who asks (Type.GetType(name) looks in the caller's assembly). In a hooked method the caller
    /// becomes Harmony's, and the answer changes for the whole game: only allowed where the hook puts it right again.
    /// </summary>
    static int CallerSensitive(Harmony harmony)
    {
        string[] putRight = { "TryGetDetailModelType" };
        int bad = 0;
        foreach (MethodBase method in harmony.GetPatchedMethods())
            foreach (var (_, operand) in PatchProcessor.ReadMethodBody(method))
                if (operand is MethodBase { DeclaringType: { } type } called && (type == typeof(Type) && called.Name == "GetType" && called.IsStatic
                    || type == typeof(Assembly) && called.Name is "GetExecutingAssembly" or "GetCallingAssembly" or "Load"))
                {
                    bool known = putRight.Contains(method.Name);
                    Console.WriteLine($"{(known ? "KNOWN" : "FAIL")}|{method.DeclaringType?.Name}.{method.Name} calls {type.Name}.{called.Name}, which answers by caller");
                    if (!known) bad++;
                }
        return bad;
    }
}
