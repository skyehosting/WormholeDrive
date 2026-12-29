using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

/// <summary>
/// The hook that is set only once a player asks for the tunnel at half the shading (Game/Client/TunnelDraw.cs), set here for real on this
/// build's renderer: the renderer's own code must be left as it was, with the calls right round its one draw, and the method must still
/// compile. (That it does what it should with a graphics card can't be seen here.)
/// </summary>
static class HalfShading
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    public static int Check(Assembly asm, Harmony harmony)
    {
        try
        {
            Type ours = asm.GetType("WormholeDrive.Game.Client.TunnelDraw", true)!, job = AccessTools.TypeByName((string)ours.GetField("Job", All)!.GetValue(null)!);
            MethodInfo draws = AccessTools.Method(job, (string)ours.GetField("Draws", All)!.GetValue(null)!);
            if (harmony.GetPatchedMethods().Contains(draws))
                return Fail("the renderer's draws are hooked before anybody asked for it");
            List<CodeInstruction> was = PatchProcessor.GetOriginalInstructions(draws);
            ours.GetMethod("Hook", All, [typeof(Harmony)])!.Invoke(null, [harmony]);
            List<CodeInstruction> now = PatchProcessor.GetCurrentInstructions(draws);
            string[] names = [.. now.Select(i => (i.operand as MemberInfo)?.Name ?? "")];
            int draw = Array.IndexOf(names, "IssueDrawCommand"), before = Array.IndexOf(names, "Before"), wanted = Array.IndexOf(names, "Wanted");
            if (draw < 0 || before != draw - 1 || wanted != draw - 11 || names[draw + 1] != "End" || names.Count(n => n == "End") != 1)
                return Fail($"the calls aren't right round the draw: {string.Join(' ', names.Skip(Math.Max(0, draw - 14)).Take(18))}");
            now.RemoveAt(draw + 1);
            now.RemoveRange(wanted - 1, before - wanted + 2);
            if (now.Count != was.Count || now.Zip(was).Any(p => p.First.opcode != p.Second.opcode || p.First.operand is MemberInfo m && !m.Equals(p.Second.operand)))
                return Fail("the renderer's own code came out changed");
            Patches set = Harmony.GetPatchInfo(draws);
            if (set.Finalizers.Count != 1 || set.Transpilers.Count != 1)
                return Fail("the rate isn't taken back when the draw fails");
            // Run with no renderer there: it fails, but inside, in the renderer's own code. Were it not sound it would never be entered.
            if (Run(draws) is not { } failed || failed.StackTrace?.Contains(draws.Name) != true)
                return Fail("the hooked method can't be run");
            Console.WriteLine($"HALF SHADING|hooked on this build|{was.Count} instructions of the renderer's as they were, the calls right round its one draw; it runs");
            return 0;
        }
        catch (Exception ex)
        {
            return Fail($"{(ex as TargetInvocationException)?.InnerException ?? ex}");
        }
    }

    private static Exception Run(MethodInfo draws)
    {
        // (By a method made for it: spans can't be handed over by reflection.)
        var call = new DynamicMethod("run", null, [typeof(object)], typeof(HalfShading).Module, true);
        ILGenerator code = call.GetILGenerator();
        code.Emit(OpCodes.Ldarg_0);
        foreach (ParameterInfo p in draws.GetParameters())
            code.Emit(OpCodes.Ldloc, code.DeclareLocal(p.ParameterType));
        code.Emit(OpCodes.Callvirt, draws);
        code.Emit(OpCodes.Ret);
        Type job = draws.DeclaringType!.Assembly.GetType("Keen.VRage.Render12.GeometryStage.Passes.TransparentPassJob", true)!;
        try
        {
            call.CreateDelegate<Action<object>>()(System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(job));
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private static int Fail(string why)
    {
        Console.WriteLine($"FAIL|half shading|{why}");
        return 1;
    }
}
