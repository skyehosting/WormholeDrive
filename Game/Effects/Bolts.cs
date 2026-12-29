using Keen.VRage.Core;
using Keen.VRage.Core.Render;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.Data;
using Keen.VRage.Render.EngineComponents;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// Lightning that strikes a ship in the dark passage: a few bolts at most, each flickering for a third of a second between the
/// clouds and where it hit, moving with the ship. And the small one that jumps on a station machine (LiveCore).
/// </summary>
internal sealed class Bolts : IDisposable
{
    private const double Lasts = 0.34;
    private const RenderFlags Flags = RenderFlags.SkipCulling | RenderFlags.SkipFarPlaneCulling;

    private sealed class Bolt(RootEntity root, ModelEntity model, PointLightEntity light)
    {
        public RootEntity Root { get; } = root;
        public ModelEntity Model { get; } = model;
        public PointLightEntity Light { get; } = light;
        public double Since = double.NegativeInfinity;
        public Vector3D From, At;       // from the ship, in its own directions
        public uint Seed;
        public bool Shown;
    }

    private readonly FieldMaterial _material;
    private readonly IRuntimeMeshData _mesh;
    private readonly RuntimeModel _model;
    private readonly Bolt[] _bolts;
    private readonly ColorLinear _bright;
    private int _next;

    /// <param name="most">So many at once.</param>
    /// <param name="bright">The light of one that has just struck; null: of one that strikes a ship.</param>
    public Bolts(EffectSettings settings, int most = 5, ColorLinear? bright = null)
    {
        _bright = bright ?? new ColorLinear(0.75f, 0.70f, 1f, 1f) * 6000f;
        _material = FieldMaterial.Bolt(settings);
        RenderContracts render = RenderEngineComponent.Instance.RenderContracts;
        _mesh = FieldMesh.Bolt(_material.Definition);
        _model = render.CreateRuntimeModel(_mesh, RenderRuntimeDataType.Unknown);
        _bolts = Enumerable.Range(0, most).Select(_ =>
        {
            RootEntity root = render.CreateRootEntity("WormholeBolt", WorldTransform.Identity);
            return new Bolt(root, render.CreateModelEntity("WormholeBolt", _model, RelativeTransform.Identity, root, Flags),
                render.CreatePointLightEntity("WormholeBoltLight", default, RelativeTransform.Identity, root, RelativeTransform.Identity, null, castShadows: false));
        }).ToArray();
    }

    /// <param name="from">Where it comes from and where it strikes, seen from the ship, in its own directions.</param>
    public void Strike(double now, Vector3D from, Vector3D at)
    {
        Bolt b = _bolts[_next = (_next + 1) % _bolts.Length];
        (b.Since, b.From, b.At, b.Seed) = (now, from, at, (uint)(b.Seed * 31 + _next * 7 + 5) & 0xFF);
    }

    public void Tick(double now, WorldTransform? ship)
    {
        foreach (Bolt b in _bolts)
        {
            double life = (now - b.Since) / Lasts;
            bool show = ship != null && life is >= 0 and < 1;
            if (show && ship is { } s)
            {
                Vector3D at = s.Position + Vector3D.Transform(b.At, s.Orientation), from = s.Position + Vector3D.Transform(b.From, s.Orientation), way = from - at;
                double length = Math.Max(0.1, way.Length());
                var place = new WorldTransform(at, TunnelView.Facing(way / length));
                b.Root.UpdateTransform(in place);
                b.Model.SetEntityCustomData<SafeZoneMeshData>(new SafeZoneMeshData((float)length, new ColorSRGB { PackedValue = (uint)(life * 255) | b.Seed << 8 }));
                float strong = (float)(Math.Exp(-life * 4) * (0.6 + 0.4 * Math.Cos(life * 40)));
                b.Light.SetParameters(_bright * strong, null);
            }
            if (show == b.Shown)
                continue;
            b.Shown = show;
            b.Model.SetRenderFlagsState(RenderFlags.Visible, show);
            if (!show)
                b.Light.SetParameters(default, null);
        }
    }

    public void Dispose()
    {
        foreach (Bolt b in _bolts)
        {
            b.Light.Dispose();
            b.Model.Dispose();
            b.Root.Dispose();
        }
        _model.Dispose();
        (_mesh as IDisposable)?.Dispose();
        _material.Dispose();
    }
}
