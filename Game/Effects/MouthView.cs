using Keen.VRage.Core;
using Keen.VRage.Core.Render;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.Data;
using Keen.VRage.Render.EngineComponents;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// One mouth standing in the world: the opening one looks into, the flares round its rim, and its light. The meshes have
/// radius 1 and their size is a number sent with them, so growing and shrinking costs nothing.
/// </summary>
internal sealed class MouthView : IDisposable
{
    private static readonly Guid BlueFlare = new("56d51893-4726-45cc-b8b9-a78fcec8146b");
    private static readonly float[] Unstable = [1f, 0.63f, 0.32f], Blood = [0.68f, 0.10f, 0.14f];
    private const RenderFlags Flags = RenderFlags.Visible | RenderFlags.SkipCulling | RenderFlags.SkipFarPlaneCulling;
    private static readonly float[] Ember = [1f, 0.42f, 0.22f]; // square roots, as every colour here
    private readonly bool _dark, _plain;
    private bool _shown = true;
    private double _scale = 1;
    private Quaternion _turn;

    private readonly MouthCycle _cycle;
    private readonly EffectSettings _settings;
    private readonly RootEntity _root;
    // The cloud round the rim and the shock wave are volumes: the opening draws them when seen squarely, two upright cards
    // through the axis when seen near edge on (see CardVolume in WormholeField.hlsli).
    private readonly IRuntimeMeshData _openingMesh, _cardsMesh, _shroudMesh;
    // Hides what has gone through from everywhere but through the opening. Only there while a ship passes.
    private readonly RuntimeModel _shroudModel;
    private readonly ModelEntity _shroud;
    private bool _shrouds;
    private readonly RuntimeModel _openingModel;
    private readonly ModelEntity _opening;
    private readonly RuntimeModel _cardsModel;
    private readonly ModelEntity _cards;
    private readonly PointLightEntity _light;
    // Light pours out of the opening on the side ships see into. Ordinary lights reach 20 m in this game, these 150.
    private readonly List<SpotLightEntity> _floods = new();
    private readonly float _behind;
    private readonly FlareDefinition? _flare;
    private const double LightFade = 0.25;           // seconds its light takes to go or come back as the viewer passes into it or out
    private double _lit = 1, _litAge = double.NaN;    // how much of its light is on, and at what age that was worked out

    /// <summary>Where it stands in the world.</summary>
    public Vector3D Stands { get; }
    /// <summary>Where it is drawn now: there, but for a moment on the way in or out, when the world round the viewer has already changed.</summary>
    public Vector3D Centre { get; private set; }
    /// <summary>The way ships go through it.</summary>
    public Vector3D Axis { get; }
    /// <summary>Where in its life it is, as drawn (<see cref="MouthCycle.Stage"/>): exactly 1 while it stands open.</summary>
    public double Stage { get; private set; }
    /// <summary>Which way it tears open, and which side of it turns colour first.</summary>
    public int Seed => _cycle.Seed;
    /// <summary>How long ago a ship last broke its surface, in seconds.</summary>
    public double? TouchedFor { get; private set; }
    public double Radius => _cycle.Radius;
    /// <summary>The way its tunnel runs: with the traffic at an entrance, against it at an exit.</summary>
    public Vector3D Inwards => Kind == MouthKind.Exit ? -Axis : Axis;
    private readonly Vector3D _across, _upward;

    /// <param name="axis">The way ships go through it.</param>
    public MouthView(Vector3D centre, Vector3D axis, MouthKind kind, MouthCycle cycle, MouthMaterials materials, EffectSettings settings, bool dark = false)
    {
        (_dark, _plain) = (dark, FieldMaterial.Plain(settings));
        (FieldMaterial opening, FieldMaterial cards, FieldMaterial shroud) = materials.For(kind, dark);
        Stands = Centre = centre;
        Kind = kind;
        Axis = Vector3D.Normalize(axis);
        _cycle = cycle;
        _settings = settings;
        // The tunnel behind the opening runs along the mesh's forward: with the traffic at an entrance, against it at an exit.
        Vector3 inwards = (Vector3)(kind == MouthKind.Exit ? -Axis : Axis);
        Vector3 up = MathF.Abs(inwards.Y) < 0.9f ? Vector3.Up : Vector3.Right;
        var place = new WorldTransform(centre, Quaternion.CreateFromForwardUp(inwards, up));
        _turn = place.Orientation;
        _across = Vector3D.Transform(new Vector3D(1, 0, 0), place.Orientation);
        _upward = Vector3D.Transform(new Vector3D(0, 1, 0), place.Orientation);

        RenderContracts render = RenderEngineComponent.Instance.RenderContracts;
        _root = render.CreateRootEntity("WormholeMouth", in place);
        _openingMesh = FieldMesh.Opening(opening.Definition, _plain);
        _openingModel = render.CreateRuntimeModel(_openingMesh, RenderRuntimeDataType.Unknown);
        _opening = render.CreateModelEntity("WormholeOpening", _openingModel, RelativeTransform.Identity, _root, Flags);
        _cardsMesh = FieldMesh.Cards(cards.Definition);
        _cardsModel = render.CreateRuntimeModel(_cardsMesh, RenderRuntimeDataType.Unknown);
        _cards = render.CreateModelEntity("WormholeCards", _cardsModel, RelativeTransform.Identity, _root, Flags);
        _shroudMesh = FieldMesh.Shroud(shroud.Definition);
        _shroudModel = render.CreateRuntimeModel(_shroudMesh, RenderRuntimeDataType.Unknown);
        _shroud = render.CreateModelEntity("WormholeShroud", _shroudModel, RelativeTransform.Identity, _root, RenderFlags.SkipCulling | RenderFlags.SkipFarPlaneCulling);
        Singleton<DefinitionManager>.Instance.TryGetDefinition<FlareDefinition>(BlueFlare, out FlareDefinition? flare);
        // (A blue one, brightening close to. On a station gate, which people stand about near, it showed as a blue dot in the
        // middle of the opening: gates keep the light, not the flare.)
        _flare = dark || kind == MouthKind.Gate ? null : flare;
        _light = render.CreatePointLightEntity("WormholeLight", default, RelativeTransform.Identity, _root, RelativeTransform.Identity, _flare, castShadows: false);
        _behind = Math.Min(1.5f * (float)_cycle.Radius, 45f);
        for (int side = kind == MouthKind.Gate ? 0 : 1; side < 2; side++)
        {
            // From behind the opening, through it, out to where the ships come from (the mesh looks in along -Z; a spotlight
            // shines along its own -Z).
            var from = new RelativeTransform(new Vector3(0f, 0f, side == 1 ? -_behind : _behind), side == 1 ? Quaternion.CreateFromForwardUp(Vector3.Backward, Vector3.Up) : Quaternion.Identity);
            _floods.Add(render.CreateSpotLightEntity("WormholeFlood", default, FloodAngle, from, _root));
        }
        if (_plain)
            _cards.SetRenderFlagsState(RenderFlags.Visible, false);
        Show(0, null, null);
    }

    private const float FloodAngle = 1.35f;

    /// <summary>Where a point in the world is on the opening's face, in radii from its middle, the way the shader sees it.</summary>
    public (double X, double Y) Local(Vector3D at) => (Vector3D.Dot(at - Stands, _across) / Radius, Vector3D.Dot(at - Stands, _upward) / Radius);

    /// <summary>Draws it somewhere else for now, and in another size; null puts it back where it stands.</summary>
    public void Move((Vector3D Centre, double Scale)? to)
    {
        (Vector3D centre, double scale) = to ?? (Stands, 1);
        if (centre == Centre && scale == _scale)
            return;
        (Centre, _scale) = (centre, scale);
        var place = new WorldTransform(centre, _turn);
        _root.UpdateTransform(in place);
    }

    /// <summary>Not drawn while the viewer is inside of it: the tunnel shows it from there.</summary>
    public bool Shown
    {
        set
        {
            if (value == _shown)
                return;
            _shown = value;
            _opening.SetRenderFlagsState(RenderFlags.Visible, value);
            _cards.SetRenderFlagsState(RenderFlags.Visible, value && !_plain);
        }
    }

    /// <summary>A ship is going through it: what is behind the opening is in the tunnel, and seen only through the opening.</summary>
    public bool Passing { get; set; }
    /// <summary>The viewer is of the ship going through, and sees it clearly in there; others see it fade into the mist.</summary>
    public bool Aboard { get; set; }
    /// <summary>It goes in from behind: what has gone in is on this side of the opening, not the other.</summary>
    public bool Backwards { get; set; }
    /// <summary>A station's shield stands between the viewer and it: the shield shows over it.</summary>
    public bool Shielded { get; set; }

    /// <summary>Something solid stands behind it, in the view through it: it has to be masked (WormholePixel.hlsl, PASS_UNLIT).</summary>
    public bool Masked { get; set; }
    /// <summary>How much of the mask is drawn while it fades in or out: 0 a quarter of it, 3 all (<see cref="MaskFade.Level"/>).</summary>
    public int MaskLevel { get; set; } = 3;
    /// <summary>How deep and how wide the room is in which the passing ship is hidden, in radii. Who stands beyond it is seen.</summary>
    public (double Deep, double Wide) Room { get; set; }
    public MouthKind Kind { get; }

    /// <summary>The way out of the dark passage. It has no back of its own to go into.</summary>
    public bool Dark => _dark;

    private (float Ahead, float Back) _rock;
    private FieldMaterial? _rockOpening, _rockCards; // its own, where the others' won't do

    /// <summary>
    /// Where rock begins behind it, the way its tunnel runs and on its other side (<see cref="RockFace.Told"/>). From there on
    /// nothing is taken for a ship that has gone in. Rock never moves, so it is said in the material, of which such a mouth gets its own.
    /// </summary>
    public (float Ahead, float Back) Rock
    {
        set
        {
            if (value == _rock || _plain)
                return;
            _rock = value;
            (FieldMaterial? opening, FieldMaterial? cards) = (_rockOpening, _rockCards);
            (_rockOpening, _rockCards) = (FieldMaterial.Opening(_settings, Kind, _dark, value), FieldMaterial.Cards(_settings, Kind, _dark, value));
            _opening.SetMaterial(FieldMesh.Part, _rockOpening.Definition);
            _cards.SetMaterial(FieldMesh.Part, _rockCards.Definition);
            opening?.Dispose();
            cards?.Dispose();
        }
    }

    /// <param name="bolt">The lightning now, from the mouth's <see cref="ArcStorm"/>.</param>
    /// <param name="wake">The ripples of ships going through; no bolt strikes while they run.</param>
    public void Show(double age, (int Direction, double Life)? bolt, Wake? wake)
    {
        // The meshes keep the full radius; the shader draws the opening's shape for the stage, from warp to ring to nothing.
        double stage = Stage = _cycle.ShownStage(age);
        TouchedFor = wake?.Younger ?? wake?.Age;
        float radius = (float)(_cycle.Radius * _scale);
        double flash = bolt is { } b ? 1.2 * Math.Exp(-b.Life * 7) + 0.6 * Math.Max(0, 1 - Math.Abs(b.Life - 0.38) / 0.07) : 0; // lightning lights the scene
        // Its light goes as the mouth does: a dim blood red as it begins, orange while unsteady, then its own colour.
        float hot = (float)MouthCycle.Unsteady(stage), dark = (float)MouthCycle.Dark(stage);
        float[] c = Blend(Blend(_dark ? Ember : _settings.Colour, Unstable, hot), Blood, dark);
        // (While a ship passes, the mask stands just behind it: how deep it reaches rides along while the mouth holds open, next to nothing
        // before its bow is in. Drawn where a trip has it now, nobody knows: the ship was looked for where the mouth stands.)
        double? deep = Passing && (Room.Deep > 0 || Centre == Stands) ? Room.Deep : null;
        var data = new SafeZoneMeshData(Wake.PackSize(radius, wake, Passing, Aboard, Backwards, Shielded, Masked), Pack(stage, _cycle.Seed, bolt, wake, MaskLevel, deep));
        if (_plain) // (the game's material takes what we send for what it is called: a size and a colour)
            data = new SafeZoneMeshData(radius * (float)_cycle.Aperture(age), new ColorSRGB { PackedValue = Colour(c) });
        _opening.SetEntityCustomData<SafeZoneMeshData>(data);
        _cards.SetEntityCustomData<SafeZoneMeshData>(data);
        bool shrouds = Passing && _shown && !_plain;
        if (shrouds)
            _shroud.SetEntityCustomData<SafeZoneMeshData>(new SafeZoneMeshData(data.Scale, new ColorSRGB { PackedValue = PackBits(stage, _cycle.Seed, null) | Wake.PackRoom(Room.Deep, Room.Wide) }));
        if (shrouds != _shrouds)
            _shroud.SetRenderFlagsState(RenderFlags.Visible, shrouds);
        _shrouds = shrouds;
        // The light reaches about three times as far as the opening is wide, and blazes as it rips, strikes and pinches; once it has
        // shut, it and its flare die away. It is off while the viewer is inside it (the tunnel shows it from there), and goes and comes
        // back over a moment, not from one frame to the next: else the ship and all round it went dark or lit up at once as the view
        // passed the opening.
        double since = double.IsNaN(_litAge) ? 0 : Math.Clamp(age - _litAge, 0, LightFade);
        _litAge = age;
        _lit = Math.Clamp(_lit + (_shown ? since : -since) / LightFade, 0, 1);
        float reach = 3f * radius * (float)Math.Max(0.15, Math.Min(1, MouthCycle.Reach(stage, _cycle.Seed)));
        float strength = (float)(_lit * MouthCycle.Shine(stage, flash)) * MathF.Max(0f, _settings.LightStrength);
        var colour = new ColorLinear(c[0] * c[0], c[1] * c[1], c[2] * c[2], 1f);
        float near = MathF.Min(reach, 20f);
        // (The flare is given every time: without it the light drops it. It is as bright as the light is strong.)
        _light.SetParameters(colour * (12f * near * near * strength), _shown ? _flare : null);
        // About a third of sunlight in the opening itself, and what is left of that further out. A spotlight in this game always
        // throws shadows (it has no switch for it, and only spotlights reach this far), so the flood takes no part in the lightning
        // and eases in and out instead of snapping on as the viewer comes out of the opening: flashing, it would throw the shadow of
        // everyone it lights out ahead of them and back with every bolt. (The light round the rim, which throws none, still flashes.)
        float open = (float)Math.Clamp(MouthCycle.Reach(stage, _cycle.Seed), 0, 1);
        float steady = _shown ? (float)MouthCycle.Shine(stage) * MathF.Max(0f, _settings.LightStrength) * open : 0f;
        double step = double.IsNaN(_floodAge) ? 10 * FloodEase : Math.Clamp(age - _floodAge, 0, 0.5);
        _floodAge = age;
        _flood += (steady - _flood) * (float)(1 - Math.Exp(-step / FloodEase));
        foreach (SpotLightEntity flood in _floods)
            flood.SetParameters(colour * (60f * _behind * _behind * _flood), FloodAngle);
    }

    private const double FloodEase = 0.35; // s
    private float _flood;                  // how strongly the flood shines now, eased towards what the mouth would have
    private double _floodAge = double.NaN; // the age it was last shown at

    /// <summary>
    /// The stage and how much of the mask is drawn (bits 0-13, <see cref="MouthBits"/>), the seed (14-19), the bolt's direction (20-25)
    /// and life (26-31, 0 = none), in the bits of the per-object colour, which WormholePixel.hlsl reads back as numbers. While it holds
    /// open, the stage is exactly 1 and the first bits say instead how deep a ship passing through reaches.
    /// </summary>
    internal static uint PackBits(double stage, int seed, (int Direction, double Life)? bolt, int maskLevel = 3, double? passingDeep = null)
    {
        uint life = bolt is { } b ? (uint)Math.Clamp(Math.Round(b.Life * 63), 1, 63) : 0;
        uint direction = bolt is { } d ? (uint)(d.Direction & 63) : 0;
        return MouthBits.Pack(stage, maskLevel, passingDeep) | (uint)(seed & 63) << 14 | direction << 20 | life << 26;
    }

    private static float[] Blend(float[] from, float[] to, float share) => from.Zip(to, (a, b) => a + (b - a) * share).ToArray();

    private static uint Colour(float[] c) => (uint)(Math.Clamp(c[0], 0f, 1f) * 255) | (uint)(Math.Clamp(c[1], 0f, 1f) * 255) << 8 | (uint)(Math.Clamp(c[2], 0f, 1f) * 255) << 16 | 0xFF000000u;

    private static ColorSRGB Pack(double stage, int seed, (int Direction, double Life)? bolt, Wake? wake, int maskLevel, double? passingDeep) =>
        new() { PackedValue = wake is { } w ? PackBits(stage, seed, null, maskLevel, passingDeep) | w.PackAge() : PackBits(stage, seed, bolt, maskLevel, passingDeep) };

    public void Dispose()
    {
        _light.Dispose();
        foreach (SpotLightEntity flood in _floods)
            flood.Dispose();
        _opening.Dispose();
        _cards.Dispose();
        _shroud.Dispose();
        _root.Dispose();
        _openingModel.Dispose();
        _cardsModel.Dispose();
        _rockOpening?.Dispose();
        _rockCards?.Dispose();
        _shroudModel.Dispose();
        (_shroudMesh as IDisposable)?.Dispose();
        (_openingMesh as IDisposable)?.Dispose();
        (_cardsMesh as IDisposable)?.Dispose();
    }
}
