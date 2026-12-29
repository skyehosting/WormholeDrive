using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using Keen.VRage.Core.Plugins;
using Keen.VRage.Core.Project;
using Keen.VRage.Library.Reflection;
using Keen.VRage.Library.Utils;

/// <summary>One start of the game, as far as its plugins go.</summary>
static class OneStart
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    public static int Run(LoadCase its, string dll, string scratch)
    {
        scratch = Path.Combine(scratch, its.Name.Replace(' ', '-'));
        if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        Directory.CreateDirectory(scratch);
        if (its.Bare)
            File.Copy(dll, dll = Path.Combine(scratch, Path.GetFileName(dll)));
        string[] before = its.Before == null ? [] : [Path.Combine(AppContext.BaseDirectory, OtherHarmony.Folder, its.Before, "0Harmony.dll")];

        // The game indexes its own types before it looks for plugins.
        Singleton<MetadataManager>.Instance.PushContext(Assembly.Load("SpaceEngineers2"));
        var host = new PluginHost(["-appData:" + scratch, "-plugins:" + string.Join(';', [.. before, dll])]);
        Assembly ours = host.Plugins.Single().GetType().Assembly;
        Type log = ours.GetType("SE2Core.Log", true);
        log.GetProperty("Path").SetValue(null, Path.Combine(scratch, "plugin.log")); // (else it goes to the player's own folder)
        host.InvokeOnBeforeProjectsLoaded(new List<VRageProject>());

        var problems = new List<string>();
        void Must(bool so, string what) { if (!so) problems.Add(what); }
        bool Says(string type, string property) => (bool)ours.GetType(type, true).GetProperty(property, Any).GetValue(null);
        string harmony = string.Join(" and ", AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "0Harmony").Select(a => a.GetName().Version.ToString(3)));
        Must(harmony == (its.Before ?? (its.Bare ? "" : "2.4.3")), $"the Harmony in the game is \"{harmony}\"");
        // Whatever happens, a world has to keep our blocks: their types and their content are in the game.
        Must(Singleton<MetadataManager>.Instance.ActiveContext.Assemblies.Contains(ours), "the game doesn't know our types");
        Must(its.Bare || Says("WormholeDrive.Game.PluginPaths", "ContentAdded"), "our blocks are not in the game");
        host.Plugins.Single().GetType().GetMethod("EngineTick", Any).Invoke(host.Plugins.Single(), null);
        bool missing = Says("WormholeDrive.Game.OurHarmony", "Missing"); // (what its panels go by)
        Must(missing == !its.Works, its.Works ? "it can't use that Harmony" : "it doesn't see that it can't use that Harmony");
        string found = !missing ? HooksAndMethods(ours, Must) + (TunnelHook(host.Plugins.Single(), Must) ? ", the tunnel's too" : "") : "no wormholes, but the game goes on";
        log.GetMethod("Close").Invoke(null, null);
        string[] lines = File.ReadAllLines(Path.Combine(scratch, "plugin.log")), told = [.. lines.Where(l => l.Contains("There are no wormholes in this game"))];
        Must(told.Length == (its.Works ? 0 : 1), its.Works ? "the log speaks of a problem" : "the log doesn't say what to do");
        Must(its.Works || its.Bare || lines.Count(l => l.Contains("Don't save under a new name")) == 1, "the log doesn't warn of what a save would lose");

        foreach (string problem in problems) Console.WriteLine($"FAIL|{its.Name}|{problem}");
        if (problems.Count == 0) Console.WriteLine($"LOAD OK|{its.Name}|{found}");
        foreach (string line in told) Console.WriteLine($"  {line[(line.IndexOf(']') + 2)..]}");
        Console.Out.Flush();
        Environment.Exit(problems.Count == 0 ? 0 : 1); // (without waiting for what the game has started)
        return 1;
    }

    /// <summary>The one hook that is only set as the first wormhole shows, and the only one that writes into a method of the game: into the renderer's drawing.</summary>
    private static bool TunnelHook(object plugin, Action<bool, string> must)
    {
        try
        {
            Assembly.Load("VRage.Render12");
            object ours = plugin.GetType().GetField("_harmony", Any).GetValue(plugin), harmony = ours.GetType().GetField("_harmony", Any).GetValue(ours);
            Type draw = ours.GetType().Assembly.GetType("WormholeDrive.Game.Client.TunnelDraw", true);
            bool there = (bool)draw.GetMethod("Found", Any).Invoke(null, null);
            must(there, "the renderer doesn't draw as the tunnel's hook needs it");
            if (there) draw.GetMethod("Hook", Any, [harmony.GetType()]).Invoke(null, [harmony]);
            return there;
        }
        catch (Exception ex)
        {
            must(false, $"the tunnel's hook can't be set: {ex.GetBaseException().Message}");
            return false;
        }
    }

    /// <summary>All that asks something of Harmony is asked it here: .NET looks a method's calls up as it compiles it, and Harmony a hook's as it is set.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string HooksAndMethods(Assembly ours, Action<bool, string> must)
    {
        int compiled = 0;
        // (What .NET writes itself for a delegate can't be compiled ahead, and has nothing of Harmony in it.)
        foreach (Type type in ours.GetTypes().Where(t => !t.ContainsGenericParameters && !t.IsAssignableTo(typeof(Delegate))))
            foreach (MethodBase method in type.GetMembers(Any).OfType<MethodBase>().Where(m => !m.IsAbstract && !m.ContainsGenericParameters))
                try
                {
                    RuntimeHelpers.PrepareMethod(method.MethodHandle);
                    compiled++;
                }
                catch (Exception ex)
                {
                    must(false, $"{type.FullName}.{method.Name} can't be compiled: {ex.Message}");
                }
        Type feature = ours.GetType("SE2Core.Feature", true);
        object[] all = [.. ((System.Collections.IEnumerable)feature.GetProperty("All").GetValue(null)).Cast<object>()];
        object[] off = [.. all.Where(f => !(bool)feature.GetProperty("On").GetValue(f))];
        must(all.Length > 20, $"only {all.Length} features");
        foreach (object f in off)
            must(false, $"\"{feature.GetProperty("Name").GetValue(f)}\" is off: {feature.GetProperty("OffReason").GetValue(f)}");
        return $"{compiled} methods compiled, {all.Length - off.Length} of {all.Length} features on";
    }
}
