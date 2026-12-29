using Keen.VRage.Core.Render;
using Keen.VRage.Core.Render.Data;
using Keen.VRage.Core.Render.Materials;
using Keen.VRage.Core.Render.Materials.Templates;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Data;
using Keen.VRage.Render.Data.VertexFormat;
using Keen.VRage.Render.EngineComponents;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// The material of an opening, its edge-on cards or a tunnel, made while the game runs. Lives from when a world is shown until
/// just before it unloads.
/// </summary>
internal sealed class FieldMaterial : IDisposable
{
    private static readonly Guid SafeZoneState = new("6566e25c-7571-4f2b-b74b-3298226a80e6");
    private static readonly Guid StreakTexture = new("6ce42f1a-636e-4224-8535-4f95c02257ca");

    // One for each shader it may need: a tunnel's by where in it the view is (TunnelPart), anything else has one.
    private readonly Dictionary<TunnelPart, (SafeZoneFieldMaterialDefinitionObjectBuilder Made, SafeZoneFieldMaterialDefinition Definition)> _parts = new();
    private readonly TunnelPart _first;
    private readonly float _web;
    private readonly float? _flow; // (null: the game's own shield material, which knows of no way)
    private readonly bool _sways = ServerRules.ShipSways; // (a tunnel is made again once that changes)
    private int _leftOut;
    private float? _runsOn;
    private double _begins;

    public SafeZoneFieldMaterialDefinition Definition => _parts[_first].Definition;

    /// <summary>A tunnel's, in the Citizen style.</summary>
    public bool Citizen => _first == TunnelPart.CitizenEnd;

    /// <summary>The tunnel's for that part of the way; the one it has, if it is no tunnel's.</summary>
    public SafeZoneFieldMaterialDefinition For(TunnelPart part) => _parts.TryGetValue(part, out var made) ? made.Definition : Definition;

    private FieldMaterial(IReadOnlyList<TunnelPart> parts, float web, float? flow, Func<TunnelPart, SafeZoneFieldMaterialDefinitionObjectBuilder> make)
    {
        (_first, _web, _flow) = (parts[0], web, flow);
        foreach (TunnelPart part in parts)
        {
            SafeZoneFieldMaterialDefinitionObjectBuilder made = make(part);
            _parts[part] = (made, RuntimeDefinitionHelper.Create<SafeZoneFieldMaterialDefinition>(made, null, keepBuilderGuid: true));
            RenderEngineComponent.Instance.CommandBuffer.MaterialSystem_AddRuntimeMaterial(_parts[part].Definition);
        }
    }

    /// <summary>
    /// Draws the Citizen tunnel with this many steps of detail left out (<see cref="TunnelDetail"/>): the same materials, with that one number
    /// told anew, so nothing has to be put on the tunnel again.
    /// </summary>
    public void LeaveOut(int steps)
    {
        if (steps == _leftOut || !Citizen)
            return;
        _leftOut = steps;
        TellAnew(b => b.CollisionHighlightDistance = TunnelRoute.Told(_web, true, steps, _sways));
    }

    /// <summary>
    /// Has the Citizen tunnel's walls run on by the picture's own clock (<see cref="Rules.RunOn"/>), or, with null, stand where each step of the
    /// world has them. As with <see cref="LeaveOut"/>, the same materials are told anew.
    /// </summary>
    public void RunOn(float? told)
    {
        if (told == _runsOn || !Citizen)
            return;
        _runsOn = told;
        TellAnew(b => b.RefractiveIndex = Rules.RunOn.InMaterial(told, (float)Surface.Tunnel));
    }

    /// <summary>
    /// Has a tunnel begin where on their common way this trip does (<see cref="SharedWay"/>), so that the shader knows what may stand along it. Told once a trip:
    /// as with <see cref="LeaveOut"/>, the same materials are told anew.
    /// </summary>
    public void Begin(double begins)
    {
        if (begins == _begins)
            return;
        _begins = begins;
        if (_flow is { } flow)
            TellAnew(b => b.HighlightFalloffPower = TunnelRoute.PackBegins(flow, begins));
    }

    private void TellAnew(Action<SafeZoneFieldMaterialDefinitionObjectBuilder> tell)
    {
        foreach ((TunnelPart part, var had) in _parts.ToList())
        {
            tell(had.Made);
            _parts[part] = (had.Made, RuntimeDefinitionHelper.Create<SafeZoneFieldMaterialDefinition>(had.Made, null, keepBuilderGuid: true));
            RenderEngineComponent.Instance.CommandBuffer.MaterialSystem_ReuploadMaterial(_parts[part].Definition);
        }
    }

    /// <param name="rock">Where rock begins on the side its tunnel runs to and on the other (<see cref="RockFace.Told"/>).</param>
    public static FieldMaterial Opening(EffectSettings settings, MouthKind kind, bool dark = false, (float Ahead, float Back) rock = default) =>
        Create(settings, Surface.Mouth, Way(kind, dark), settings.Steps, rock);
    public static FieldMaterial Cards(EffectSettings settings, MouthKind kind, bool dark = false, (float Ahead, float Back) rock = default) =>
        Create(settings, Surface.Cards, Way(kind, dark), settings.Steps, rock);
    // The tunnel fills the whole screen, so it marches fewer steps than a mouth.
    /// <param name="farSky">How the sky beyond its exit stands to it (<see cref="FarSky.Turn"/>), for one ride's tunnel; null while that isn't known.</param>
    /// <param name="citizen">In that style, whatever the settings say.</param>
    public static FieldMaterial Tunnel(EffectSettings settings, bool dark = false, Quaternion? farSky = null, bool? citizen = null) =>
        Create(settings, Surface.Tunnel, dark ? 3f : 1f, (int)(settings.Steps * 0.65f), farSky: farSky, citizen: citizen);
    public static FieldMaterial Bolt(EffectSettings settings) => Create(settings, Surface.Bolt, 1f, 8);
    public static FieldMaterial Streamer(EffectSettings settings, bool dark = false) => Create(settings, Surface.Streamer, dark ? 3f : 1f, 8);

    public static FieldMaterial Shroud(EffectSettings settings, MouthKind kind, bool dark = false) =>
        Create(settings, Surface.Shroud, Way(kind, dark), 8);

    /// <summary>Whether wormholes have to do with the game's own shield material: a plain disc in their colour, and no more.</summary>
    public static bool Plain(EffectSettings settings) => settings.SimpleMaterial || !WormholeShaders.Available;

    /// <summary>How much of the web the tunnel shows, 0 to 5: as the server sets it, or as the player does (EffectSettings.WebFromServer).</summary>
    public static float WebNow(EffectSettings settings) =>
        settings.WebFromServer && ServerRules.Web is { } server ? server : TunnelRoute.Web(settings.TunnelBranches, settings.TunnelWeb);

    /// <summary>Whether the tunnel is drawn in the Citizen style: as the player chose, or as the server sets it. Never while it is held back.</summary>
    public static bool CitizenNow(EffectSettings settings) => TunnelRoute.Shown(settings.TunnelStyle, ServerRules.Style) == TunnelRoute.Citizen;

    /// <summary>What a tunnel made now is told of all that (<see cref="TunnelRoute.Told"/>).</summary>
    public static float ToldNow(EffectSettings settings) => TunnelRoute.Told(WebNow(settings), CitizenNow(settings), sways: ServerRules.ShipSways);

    private static float Sane(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 10f) : 1f;

    /// <summary>
    /// How hard space bends as it tears and how much dark dust an entrance draws in, each 0 to 2, in one number: hundredths of the
    /// first times 1024 and hundredths of the second, whole numbers the shader takes apart exactly (WormholePixel.hlsl).
    /// </summary>
    private static float Strengths(float tearBend, float dust)
    {
        static float Hundredths(float value) => MathF.Round((float.IsFinite(value) ? Math.Clamp(value, 0f, 2f) : 1f) * 100f);
        return Hundredths(tearBend) * 1024f + Hundredths(dust);
    }

    // A station gate draws as a way in from its station's side, so from behind (its far face) it shows what every back does:
    // the ember-orange rim and the burning dark beyond, where going in leads.
    private static float Way(MouthKind kind, bool dark) => kind switch { MouthKind.Exit => dark ? -2f : -1f, _ => 1f };

    private enum Surface { Mouth, Cards, Tunnel, Shroud, Bolt, Streamer }

    private static FieldMaterial Create(EffectSettings settings, Surface surface, float flow, int steps, (float Ahead, float Back) rock = default, Quaternion? farSky = null, bool? citizen = null)
    {
        bool inCitizen = surface == Surface.Tunnel && !Plain(settings) && (citizen ?? CitizenNow(settings));
        return new FieldMaterial(inCitizen ? TunnelParts.Citizen : TunnelParts.Classic, WebNow(settings), Plain(settings) ? null : flow, part => Numbers(settings, surface, flow, steps, rock, farSky, part));
    }

    private static SafeZoneFieldMaterialDefinitionObjectBuilder Numbers(EffectSettings settings, Surface surface, float flow, int steps, (float Ahead, float Back) rock, Quaternion? farSky, TunnelPart part)
    {
        var b = DefinitionHelper.CreateObjectBuilder<SafeZoneFieldMaterialDefinitionObjectBuilder>();
        b.AnimationSpeedFar = Vector2.Zero; // (never anything else: the game's vertex shader moves TexCoordFar by it, by which ours knows where the eye is)
        b.UVScaleFar = Vector2.One;
        b.TransitionCloseDistance = 1e6f;
        b.TransitionFarDistance = 2e6f;
        if (!Plain(settings))
        {
            // What each number means here is at the top of WormholePixel.hlsl.
            b.DefaultState = CloudState(behindThings: surface is not (Surface.Bolt or Surface.Streamer),
                masks: settings.HideOutside && surface is (Surface.Mouth or Surface.Tunnel), surface == Surface.Tunnel ? part : null);
            b.AnimationSpeed = new Vector2(3f * Sane(settings.TunnelGlow), Sane(settings.HullLight)); // (it only moves texture coordinates the shader doesn't use)
            // The rim's tint rides in fields the shader doesn't otherwise use (see the top of WormholePixel.hlsl).
            float[] tint = settings.Colour;
            b.UVScale = new Vector2(tint[0] * tint[0], tint[1] * tint[1]);
            b.HighlightStrength = tint[2] * tint[2];
            b.RefractiveIndex = (float)surface; // (a Citizen tunnel's shader knows what it is without, and is told something else in it: RunOn)
            b.HighlightFalloffPower = flow;
            b.CollisionHighlightDistance = Math.Clamp(steps, 8, 64);
            // The tunnel marches as many steps whatever it is told: there the same number carries how much of the web it is one strand of.
            if (surface == Surface.Tunnel)
                b.CollisionHighlightDistance = TunnelRoute.Told(WebNow(settings), part != TunnelPart.Classic, sways: ServerRules.ShipSways);
            b.EmissivityStrength = float.IsFinite(settings.Brightness) ? Math.Clamp(settings.Brightness, 0.01f, 20f) : 1f;
            (b.EdgeSmoothness, b.TransitionCloseDistance) = rock; // where rock begins on either side
            // A tunnel has no rock: there the same numbers, and one more, say how the sky beyond its exit stands to it. Left as they
            // are (the last 2e6), nothing is known of that sky.
            if (farSky is { } turn)
                (b.EdgeSmoothness, b.TransitionCloseDistance, b.TransitionFarDistance) = FarSky.Packed(turn);
            // A mouth and its cards have no use for the last of them: there it carries two more of the player's settings.
            if (surface is Surface.Mouth or Surface.Cards)
                b.TransitionFarDistance = Strengths(settings.TearBend, settings.Dust) + (CitizenNow(settings) ? 262144f : 0f);   // (what is seen of the tunnel through it: WormholePixel.hlsl)
        }
        else
        {
            if (!Singleton<DefinitionManager>.Instance.TryGetDefinition<MaterialStateDefinition>(SafeZoneState, out MaterialStateDefinition? stock))
                throw new InvalidOperationException("The game's safe-zone material is missing.");
            b.DefaultState = stock;
            b.OpacityTexture = new ResourceHandle<TextureAsset>(StreakTexture);
            b.AnimationSpeed = new Vector2(0.05f * flow, 0.2f * flow);
            b.UVScale = new Vector2(2f, 2f);
            float brightness = float.IsFinite(settings.Brightness) ? Math.Clamp(settings.Brightness, 0.01f, 20f) : 1f;
            b.EmissivityStrength = 2f * brightness;
            b.HighlightStrength = 8f * brightness;
            b.HighlightFalloffPower = 4f;
            b.EdgeSmoothness = 0.05f;
            b.RefractiveIndex = 1.05f;
        }
        return b;
    }

    /// <summary>Always the same id, so every wormhole material shares one shader state instead of each adding its own.</summary>
    private static readonly Guid CloudStateId = new("9a3c6f1e-2b4d-4e8a-a1c7-5d0e9f3b7a62"), DepthlessStateId = new("9a3c6f1e-2b4d-4e8a-a1c7-5d0e9f3b7a63"), MaskStateId = new("9a3c6f1e-2b4d-4e8a-a1c7-5d0e9f3b7a64");
    /// <summary>And one for each part of a tunnel, with the mask and without: the last figure counts them.</summary>
    private static Guid TunnelStateId(TunnelPart part, bool masks) => new($"9a3c6f1e-2b4d-4e8a-a1c7-5d0e9f3b7b{(int)part * 2 + (masks ? 1 : 0):x2}");

    private static readonly HashSet<Guid> CitizenTunnelStates = [.. TunnelParts.Citizen.SelectMany(part => new[] { TunnelStateId(part, true), TunnelStateId(part, false) })];
    /// <summary>Whether a material state is that of a Citizen tunnel seen from inside: nothing else has these.</summary>
    public static bool IsCitizenTunnel(Guid state) => CitizenTunnelStates.Contains(state);

    /// <summary>What the shader leaves out for it (WormholeField.hlsli says what each stands for): a tunnel's part draws only that, anything else no tunnel.</summary>
    private static string[] Only(TunnelPart? part) => part switch
    {
        null => ["TUNNEL_OPENING"],
        TunnelPart.Classic => ["TUNNEL_CLASSIC"],
        TunnelPart.CitizenEnd => ["TUNNEL_CITIZEN"],
        TunnelPart.CitizenDeep => ["TUNNEL_CITIZEN", "TUNNEL_DEEP"],
        _ => ["TUNNEL_CITIZEN", "TUNNEL_DEEP", "TUNNEL_FAR"],
    };

    /// <summary>Our pixel shader on the safe zone's vertex shader, parameter block and per-object data.</summary>
    /// <param name="behindThings">Drawn behind solid things too: the shader itself then looks how far off they are, and which of them it must cover.</param>
    /// <param name="masks">Drawn into the scene itself first, before anything see-through, so that nothing behind it is left in the picture.</param>
    /// <param name="part">Which part of a tunnel it draws; null for anything else.</param>
    private static MaterialStateDefinition CloudState(bool behindThings, bool masks, TunnelPart? part)
    {
        var s = DefinitionHelper.CreateObjectBuilder<MaterialStateDefinitionObjectBuilder>();
        s.Guid = part is { } tunnel ? TunnelStateId(tunnel, masks) : masks ? MaskStateId : behindThings ? DepthlessStateId : CloudStateId;
        s.Name = (masks ? "WormholeFieldMask" : behindThings ? "WormholeFieldOver" : "WormholeField") + part;
        s.VertexShader = new ShaderFileHandle(@"geometry\materials\safezonevertex.hlsl");
        s.PixelShader = new ShaderFileHandle(WormholeShaders.Project, WormholeShaders.Pixel);
        s.Macros.Add("FLAT_SHADING");
        s.Macros.Add("FSR_MASKS");
        s.Macros.Add("WRITE_MOTION_VECTOR");
        foreach (string only in Only(part))
            s.Macros.Add(only);
        if (masks)
            s.Macros.Add("PIXEL_SHADER_DEPTH_OFFSET");
        s.EntityDataType = typeof(SafeZoneMeshData);
        s.InstanceDataType = typeof(InstanceCustomData);
        s.GlobalDataType = typeof(GlobalCustomData);
        s.MaterialDataType = typeof(SafeZoneFieldMaterialDefinition);
        s.TopologyType = TopologyTypeEnum.Triangles;
        s.VertexStream0Type = typeof(VertexFormatPositionUV0Packed);
        s.VertexStream1Type = typeof(VertexFormatNormalTangentPacked);
        s.VertexStream2Type = typeof(VertexFormatNull);
        s.Flags = RenderSetupFlags.PassTransparent | (behindThings ? 0 : RenderSetupFlags.StateZReadEnabled) | (masks ? RenderSetupFlags.PassUnlit | RenderSetupFlags.StateZWriteEnabled : 0);
        return RuntimeDefinitionHelper.Create<MaterialStateDefinition>(s, null, keepBuilderGuid: true);
    }

    public void Dispose()
    {
        foreach (var made in _parts.Values)
            RenderEngineComponent.Instance.CommandBuffer.MaterialSystem_RemoveMaterial(made.Definition);
    }
}
