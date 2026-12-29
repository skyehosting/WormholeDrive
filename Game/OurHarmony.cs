using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using SE2Core;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game;

/// <summary>
/// Our Harmony, and what the plugin does with it as the game starts. Kept apart from <see cref="WormholePlugin"/>: that one the game makes before it
/// has a window, and an error there ends it without a word. So it has to come up even where there is no Harmony for us (<see cref="HarmonyClash"/>).
/// </summary>
internal sealed class OurHarmony
{
    private const string File = "0Harmony";
    private readonly Harmony _harmony;

    // (Never folded into whoever calls it, who would then need Harmony to run at all.)
    [MethodImpl(MethodImplOptions.NoInlining)]
    private OurHarmony() => _harmony = new Harmony(Hooks.HarmonyId);

    /// <summary>Nothing of ours is hooked into this game, so it has no wormholes.</summary>
    public static bool Missing { get; private set; }

    /// <summary>Null if there is none we can use: then the log says why, and the game goes on without wormholes.</summary>
    public static OurHarmony? Make()
    {
        try
        {
            return new OurHarmony();
        }
        catch (Exception ex)
        {
            GiveUp(ex);
            return null;
        }
    }

    /// <summary>Must be in place before the renderer starts, which reads its shader folders once.</summary>
    public void InstallShaders()
    {
        try
        {
            WormholeShaders.Install(_harmony);
        }
        catch (Exception ex)
        {
            Log.Write($"The wormhole shader wasn't installed at start, it is tried again when a wormhole shows: {ex.Message}");
        }
    }

    /// <summary>Every hook, once the engine is there.</summary>
    public void InstallHooks()
    {
        try
        {
            Feature.InstallAll(_harmony);
        }
        catch (Exception ex)
        {
            // (One that is new enough can lack something we use all the same. .NET says so only as it is asked for that.)
            GiveUp(ex);
            return;
        }
        foreach (Feature feature in Feature.All)
            WormholePlugin.Say($"{feature.Name}: {(feature.On ? "ON" : "OFF, " + feature.OffReason)}");
    }

    public void Remove() => _harmony.UnpatchAll(Hooks.HarmonyId);

    private static void GiveUp(Exception error)
    {
        Missing = true;
        WormholePlugin.Say("PROBLEM: " + (error is MissingMemberException or TypeLoadException or IOException or BadImageFormatException ? Why(error) : $"nothing could be hooked into this game, so there are no wormholes in it: {error}"));
    }

    private static string Why(Exception error)
    {
        string ours = Path.Combine(PluginPaths.Home, File + ".dll");
        Version needs = typeof(OurHarmony).Assembly.GetReferencedAssemblies().FirstOrDefault(a => a.Name == File)?.Version ?? new Version(0, 0);
        try
        {
            Assembly? loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == File);
            AssemblyName? harmony = loaded?.GetName();
            string? from = loaded is { Location.Length: > 0 } ? loaded.Location : null;
            return new HarmonyClash(needs, harmony?.Version, from, from == null ? null : BroughtBy(Path.GetDirectoryName(from)), ours, System.IO.File.Exists(ours), error.Message).Says();
        }
        catch (Exception ex)
        {
            return new HarmonyClash(needs, null, null, null, ours, true, $"{error.Message} {ex.Message}").Says();
        }
    }

    /// <summary>The plugin that lies in this folder: what is loaded from there and uses Harmony.</summary>
    private static string? BroughtBy(string? folder)
    {
        string[] there = [.. AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !a.IsDynamic && a.Location.Length > 0 && string.Equals(Path.GetDirectoryName(a.Location), folder, StringComparison.OrdinalIgnoreCase))
            .Where(a => a.GetReferencedAssemblies().Any(r => r.Name == File)).Select(a => a.GetName().Name!)];
        return there.Length == 0 ? null : string.Join(" and ", there);
    }
}
