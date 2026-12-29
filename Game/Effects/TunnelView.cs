using Keen.VRage.Core;
using Keen.VRage.Core.Render;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.Data;
using Keen.VRage.Render.EngineComponents;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// The tunnel seen from inside it, with its two ends: a closed box the eye is in, on which the shader draws what lies beyond
/// (Passage in WormholeField.hlsli). It stands in the world, not on the ship, so nothing that happens to the ship can shake it
/// or take it away.
/// </summary>
internal sealed class TunnelView : IDisposable
{
    private const RenderFlags Flags = RenderFlags.SkipCulling | RenderFlags.SkipFarPlaneCulling;

    private readonly RootEntity _root;
    private readonly IRuntimeMeshData _mesh;
    private readonly RuntimeModel _model;
    private readonly ModelEntity _box;
    private FieldMaterial _material;
    private TunnelPart _part; // (which of that material's shaders it is drawn with)
    private bool _shown, _paused;
    private static bool _cantChange; // the material couldn't be changed once: said in the log, and not tried again this game

    /// <summary>Set each frame: how many steps of detail every Citizen tunnel is drawn without (<see cref="TunnelDetail"/>).</summary>
    public static int LeftOut { get; set; }

    /// <param name="part">Which of the material's shaders to begin with; Citizen's first can draw all of it.</param>
    public TunnelView(FieldMaterial material, TunnelPart? part = null)
    {
        _part = part ?? (material.Citizen ? TunnelPart.CitizenEnd : TunnelPart.Classic);
        RenderContracts render = RenderEngineComponent.Instance.RenderContracts;
        _root = render.CreateRootEntity("WormholeTunnel", WorldTransform.Identity);
        _mesh = FieldMesh.Tunnel(material.For(_part));
        _model = render.CreateRuntimeModel(_mesh, RenderRuntimeDataType.Unknown);
        _box = render.CreateModelEntity("WormholeTunnel", _model, RelativeTransform.Identity, _root, Flags);
        _material = material;
    }

    public bool Shown => _shown;

    /// <summary>
    /// Draws it with another material from now on: the same tunnel, with the sky beyond its exit in it (<see cref="FarSkyMaterial"/>),
    /// as a mouth is given one of its own where rock stands behind it.
    /// </summary>
    /// <returns>Whether it is drawn with that material now. If not, it goes on as it was.</returns>
    public bool Use(FieldMaterial material)
    {
        if (ReferenceEquals(material, _material))
            return true;
        if (_cantChange)
            return false;
        try
        {
            _box.SetMaterial(FieldMesh.Part, material.For(_part));
            _material = material;
            return true;
        }
        catch (Exception ex)
        {
            _cantChange = true;
            Log.Write($"The sky beyond an exit can't be shown before the ship is out (the tunnel's material can't be changed), so the exit stays light until then: {ex.Message}");
            return false;
        }
    }

    /// <summary>Left out of the picture for now (<see cref="Client.Benchmark"/>), though everything else goes on as if it were there.</summary>
    public bool Paused
    {
        set
        {
            if (value == _paused)
                return;
            _paused = value;
            if (_shown)
                _box.SetRenderFlagsState(RenderFlags.Visible, !value);
        }
    }

    /// <param name="at">What the box stands on: an end of the tunnel, or a spot by the ship.</param>
    /// <param name="axis">The way of travel.</param>
    /// <param name="size">From <see cref="TunnelRoute.PackSize"/>.</param>
    /// <param name="state">From <see cref="TunnelRoute.Pack"/> or <see cref="TunnelRoute.PackRipple"/>.</param>
    /// <param name="turned">A turn in the world's directions on top of how it faces: round a ship held steady in its lane it sways and leans instead (Rules/Tilt.cs).</param>
    /// <param name="runsOn">What its walls run on by between two steps of the world (<see cref="RunOn"/>); null: they don't.</param>
    /// <param name="begins">Where on the way that all in this tunnel fly the trip begins (<see cref="SharedWay"/>).</param>
    public void Show(Vector3D at, Vector3D axis, float size, uint state, Quaternion? turned = null, float? runsOn = null, double begins = 0)
    {
        _material.Begin(begins);
        _material.LeaveOut(LeftOut);
        _material.RunOn(runsOn);
        DrawWith(TunnelParts.For(_material.Citizen, size, state));
        var place = new WorldTransform(at, turned is { } turn ? Quaternion.Normalize(turn * Facing(axis)) : Facing(axis));
        _root.UpdateTransform(in place);
        _box.SetEntityCustomData<SafeZoneMeshData>(new SafeZoneMeshData(size, new ColorSRGB { PackedValue = WormholeShaders.Available ? state : 0xFF7A3A12u }));
        if (!_shown)
            _box.SetRenderFlagsState(RenderFlags.Visible, !_paused);
        _shown = true;
    }

    /// <summary>
    /// The shader for where in the tunnel the view is. All were made ready as the world loaded (<see cref="WarmTunnels"/>); one that isn't yet,
    /// the game puts in once it is, and draws with the last until then.
    /// </summary>
    private void DrawWith(TunnelPart part)
    {
        if (part == _part || _cantChange)
            return;
        try
        {
            _box.SetMaterial(FieldMesh.Part, _material.For(part));
            _part = part;
        }
        catch (Exception ex)
        {
            _cantChange = true;
            Log.Write($"The tunnel is drawn with one shader all the way, which is slower (its material can't be changed): {ex.Message}");
        }
    }

    public void Hide()
    {
        if (_shown)
            _box.SetRenderFlagsState(RenderFlags.Visible, false);
        _shown = false;
    }

    /// <summary>The same roll about the axis as a mouth's (MouthView), so what the one shows runs on into the other.</summary>
    public static Quaternion Facing(Vector3D axis)
    {
        Vector3 forward = Vector3.Normalize((Vector3)axis);
        return Quaternion.CreateFromForwardUp(forward, MathF.Abs(forward.Y) < 0.9f ? Vector3.Up : Vector3.Right);
    }

    public void Dispose()
    {
        _box.Dispose();
        _root.Dispose();
        _model.Dispose();
        (_mesh as IDisposable)?.Dispose();
    }
}
