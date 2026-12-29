using System.Reflection;
using HarmonyLib;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// Whether the renderer has compiled the shaders that some materials of ours are drawn with. Nothing should wear them before: until then,
/// and where a shader can't be compiled, whatever wears them shows as the game's error material.
/// </summary>
internal sealed class StateWatch(IEnumerable<Guid> materials)
{
    private const double AskEvery = 0.5; // s between looks

    /// <summary>What the renderer has of a state, as far as we ask (its own type, which a plugin can't name): whether it is compiled, and whether that went well.</summary>
    private sealed record Kept(object State, PropertyInfo IsCompiled, PropertyInfo IsValid);

    private readonly List<Guid> _asked = materials.ToList();
    private readonly Dictionary<Guid, Kept> _kept = new();
    private double _askedAt = double.NegativeInfinity;

    /// <summary>All of them are compiled.</summary>
    public bool Ready { get; private set; }

    /// <summary>Looks whether they have been compiled, until they have.</summary>
    /// <exception cref="NotSupportedException">They can't be, in this game.</exception>
    public void Ask(double now)
    {
        if (Ready || now - _askedAt < AskEvery)
            return;
        _askedAt = now;
        foreach (Guid material in _asked)
        {
            if (!_kept.TryGetValue(material, out Kept? kept))
            {
                if (Find(material) is not { } found)
                    return; // (not taken in yet)
                _kept[material] = kept = found;
            }
            if (kept.IsCompiled.GetValue(kept.State) is not true)
                return;
            if (kept.IsValid.GetValue(kept.State) is not true)
                throw new NotSupportedException("the shader for it doesn't compile in this game");
        }
        Ready = true;
    }

    /// <summary>The renderer's own record of the state a material is drawn with; null while it has none.</summary>
    private static Kept? Find(Guid material)
    {
        object? all = Type.GetType("Keen.VRage.Render12.Core.CoreSystems, VRage.Render12") is { } core ? AccessTools.Field(core, "Materials")?.GetValue(null) : null;
        if (all == null)
            return null;
        object? state;
        try
        {
            state = AccessTools.Method(all.GetType(), "GetMaterialStateHandle", [typeof(Guid)])?.Invoke(all, [material]);
        }
        catch (TargetInvocationException)
        {
            return null; // (the renderer was just taking something else in, on its own thread: asked again)
        }
        return state == null ? null : new Kept(state, AccessTools.Property(state.GetType(), "IsCompiled"), AccessTools.Property(state.GetType(), "IsValid"));
    }
}
