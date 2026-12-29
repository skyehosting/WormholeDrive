using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Keen.VRage.Core.Render.Materials;
using Vortice.Direct3D12;
using WormholeDrive.Game.Effects;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Finds the one draw of the renderer that is our tunnel. The renderer draws all objects that share a material state together, with one
/// command for each state (GeometryPassJob.DrawPSOVariantsInternal goes through them); our tunnel's states are its alone, told by their
/// ids. So a call goes right before each of those commands and one right after, and one for when the method is left by an exception.
/// </summary>
internal static class TunnelDraw
{
    public const string Job = "Keen.VRage.Render12.GeometryStage.Passes.GeometryPassJob", Draws = "DrawPSOVariantsInternal", Draw = "IssueDrawCommand";

    /// <summary>The pass in which see-through things are drawn. In the other one our tunnel is in it says how deep the picture is, which has to be pixel by pixel.</summary>
    private static int _seeThrough = -1;

    /// <summary>What the hook reads, in the order it goes from one to the next; null for what isn't there.</summary>
    private static FieldInfo?[] Way(Type draw)
    {
        FieldInfo? pso = AccessTools.Field(draw, "PsoRenderInfo"), provider = Then(pso, "PSOProvider"), handle = Then(provider, "_materialStatePassHandle"), state = Then(handle, "MaterialState");
        return [pso, provider, handle, state];
        static FieldInfo? Then(FieldInfo? from, string name) => from == null ? null : AccessTools.Field(from.FieldType, name);
    }

    /// <summary>Whether this version of the renderer draws the way this counts on.</summary>
    public static bool Found()
    {
        Type? job = AccessTools.TypeByName(Job);
        MethodInfo? draws = AccessTools.Method(job, Draws), one = AccessTools.Method(job, Draw);
        return draws?.GetParameters() is [{ ParameterType.IsEnum: true } pass, { } list, ..]
            && Enum.IsDefined(pass.ParameterType, "Transparent")
            && AccessTools.Field(list.ParameterType, "_d3dCommandList")?.FieldType == typeof(ID3D12GraphicsCommandList4)
            && one?.GetParameters() is [_, { } draw] && Way(draw.ParameterType) is [.., { } state] && state.FieldType == typeof(MaterialStateDefinition)
            && PatchProcessor.ReadMethodBody(draws).Count(c => one.Equals(c.Value)) == 1;
    }

    public static void Hook(Harmony harmony) => Hook(harmony, AccessTools.Method(AccessTools.TypeByName(Job), Draws));

    internal static void Hook(Harmony harmony, MethodInfo draws)
    {
        _seeThrough = (int)Enum.Parse(draws.GetParameters()[0].ParameterType, "Transparent");
        harmony.Patch(draws, transpiler: new HarmonyMethod(typeof(TunnelDraw), nameof(Between)), finalizer: new HarmonyMethod(typeof(TunnelDraw), nameof(Left)));
    }

    /// <summary>
    /// Puts the two calls round the draw. While nothing is wanted they come to one look at a flag and one at an empty field. The way to the state can't
    /// break off: the renderer has just asked the same objects for the shader it draws with.
    /// </summary>
    private static IEnumerable<CodeInstruction> Between(IEnumerable<CodeInstruction> instructions, ILGenerator code, MethodBase original)
    {
        List<CodeInstruction> all = [.. instructions];
        int at = all.FindIndex(i => i.operand is MethodInfo { Name: Draw });
        if (at < 1 || all.FindLastIndex(i => i.operand is MethodInfo { Name: Draw }) != at || !all[at - 1].IsLdloc() || all[at - 1].operand is not LocalBuilder draw || all[at].labels.Count > 0)
            throw new InvalidOperationException("the renderer's draw isn't where it was");
        FieldInfo[] way = [.. Way(draw.LocalType).Select(f => f ?? throw new MissingFieldException(Job, Draw))];
        Label on = code.DefineLabel();
        all[at].labels.Add(on);
        all.Insert(at + 1, new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(HalfShading), nameof(HalfShading.End))));
        all.InsertRange(at,
        [
            new(OpCodes.Volatile),
            new(OpCodes.Ldsfld, AccessTools.Field(typeof(HalfShading), nameof(HalfShading.Wanted))),
            new(OpCodes.Brfalse, on),
            new(OpCodes.Ldarg_2),
            new(OpCodes.Ldfld, AccessTools.Field(original.GetParameters()[1].ParameterType, "_d3dCommandList")),
            new(OpCodes.Ldarg_1),
            new(OpCodes.Ldloca, draw),
            new(OpCodes.Ldflda, way[0]),
            new(OpCodes.Ldfld, way[1]),
            new(OpCodes.Ldfld, way[2]),
            new(OpCodes.Ldfld, way[3]),
            new(OpCodes.Call, AccessTools.Method(typeof(TunnelDraw), nameof(Before))),
        ]);
        return all;
    }

    private static void Before(ID3D12GraphicsCommandList4 list, int pass, MaterialStateDefinition state)
    {
        if (pass == _seeThrough && FieldMaterial.IsCitizenTunnel(state.Guid))
            HalfShading.Begin(list);
    }

    /// <summary>However the method is left. The exception, if there was one, goes on as it would have.</summary>
    private static void Left() => HalfShading.End();
}
