using System.Reflection;
using HarmonyLib;
using Keen.Game2.Client.WorldObjects.Shared.Render.Lights;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Components;

namespace WormholeDrive.Game.Client;

/// <summary>
/// As a wormhole tears open, the lights of the ships round it flicker and dim, as if its drive drew all the power there is. Only on
/// this player's screen: the game's own light update is run for each light with its brightness scaled on the way to the renderer
/// (<see cref="Dim"/>, hooked before each kind of render light's SetParameters), so no block's settings are touched, saved or sent.
/// Once it is over, each light is updated once more as it is. In the same way those that have gone into an opening with their ship
/// are out while they are in there (<see cref="PutOut"/>), and with them their glare.
/// </summary>
internal sealed class ShipLights(Session session) : IDisposable
{
    private const double LookEvery = 1;      // s between looks for which ships stand near, and their lights
    private const double Reach = 300;        // m past the opening's own radius that ships count as near
    private const double OutEvery = 0.5;     // s between times one that is out is sent so again: the game sends it lit as its power or its colour changes

    private static readonly MethodInfo? Update = AccessTools.Method(typeof(LightRenderComponent), "UpdateLight");
    // Whether it has a light in the renderer now: one that is off, unpowered, half built or going away has none, and an update sent for
    // it would reach the renderer with no light to change (the game itself only ever updates behind this).
    private static readonly MethodInfo? Lit = AccessTools.PropertyGetter(typeof(LightRenderComponent), "HasLight");
    [ThreadStatic] private static float _scale;
    [ThreadStatic] private static bool _scaling;

    private readonly Random _random = new();
    private readonly HashSet<LightRenderComponent> _dimmed = new();
    private readonly HashSet<LightRenderComponent> _out = new();
    private double _outAt = double.NegativeInfinity;
    private List<LightRenderComponent> _near = [];
    private double _lookedAt = double.NegativeInfinity;
    private float _level = 1, _target = 1;
    private double _nextChange;

    /// <summary>
    /// Hooked before a render light's SetParameters (point, spot, area, capsule): while <see cref="Tick"/> runs the game's own light
    /// update, the light it sends is scaled.
    /// </summary>
    public static void Dim(ref ColorLinear __0)
    {
        if (_scaling)
            __0 = new ColorLinear(__0.R * _scale, __0.G * _scale, __0.B * _scale, __0.A);
    }

    /// <summary>Once a frame.</summary>
    /// <param name="tearing">The openings tearing open now that let the lights flicker: their middle, radius and how far through the tear they are (0..1).</param>
    public void Tick(IReadOnlyList<(Vector3D Centre, double Radius, double Tear)> tearing, double now)
    {
        if (Update == null || Lit == null)
            return;
        bool stutter = tearing.Count == 0 && now < _stutterUntil;
        if (tearing.Count == 0 && !stutter)
        {
            Steady();
            return;
        }
        IReadOnlyList<(Vector3D Centre, double Radius, double Tear)> round = stutter ? [(_stutterAt, 0.0, 0.5)] : tearing;
        if (now - _lookedAt > LookEvery)
        {
            _lookedAt = now;
            _near = Near(round);
        }
        // Strongest in the middle of the tear: a few unsteady flickers as it begins, deep dips and blackouts as it rips, settling as it opens.
        // A stutter in the tunnel is gentler: a few dips, seldom out.
        double tear = round.Max(t => t.Tear);
        double strength = stutter ? 0.45 : Math.Sin(Math.PI * Math.Clamp(tear, 0, 1));
        if (now >= _nextChange)
        {
            bool blackout = _random.NextDouble() < 0.25 * strength;
            _target = blackout ? 0.03f : (float)(1 - strength * (0.35 + 0.5 * _random.NextDouble()));
            _nextChange = now + (blackout ? 0.05 + 0.08 * _random.NextDouble() : 0.04 + 0.25 * _random.NextDouble());
        }
        _level += (_target - _level) * 0.6f;
        foreach (LightRenderComponent light in _near)
            if (!_out.Contains(light))
                Send(light, _level);
    }

    /// <summary>Once a frame, before <see cref="Tick"/>: the lights that are to be out on this screen, all of them. Any that no longer is comes on again.</summary>
    public void PutOut(IReadOnlySet<LightRenderComponent> gone, double now)
    {
        if (Update == null || Lit == null || gone.Count + _out.Count == 0)
            return;
        foreach (LightRenderComponent light in _out.Where(l => !gone.Contains(l)).ToList())
        {
            _out.Remove(light);
            Send(light, 1);
        }
        bool again = now - _outAt > OutEvery;
        _outAt = again ? now : _outAt;
        foreach (LightRenderComponent light in gone)
            if (_out.Add(light) || again)
                Send(light, 0);
    }

    /// <summary>The lights of the ships round a place (the view, in the tunnel) stutter for a moment, as the ship bumps.</summary>
    public void Stutter(Vector3D at, double now)
    {
        if (now >= _stutterUntil)
            _lookedAt = double.NegativeInfinity; // (looked for afresh: the ship has flown on since)
        _stutterAt = at;
        _stutterUntil = now + 0.25 + 0.45 * _random.NextDouble();
    }

    private Vector3D _stutterAt;
    private double _stutterUntil = double.NegativeInfinity;

    /// <summary>Every light it dimmed or put out goes back to what the game has for it.</summary>
    public void Restore()
    {
        _dimmed.UnionWith(_out);
        _out.Clear();
        Steady();
    }

    /// <summary>The flicker is over: every light it dimmed goes back to what the game has for it.</summary>
    private void Steady()
    {
        foreach (LightRenderComponent light in _dimmed.Where(l => !_out.Contains(l)).ToList())
            Send(light, 1);
        _dimmed.Clear();
        _near = [];
        _lookedAt = double.NegativeInfinity;
        _level = _target = 1;
    }

    public void Dispose() => Restore();

    private void Send(LightRenderComponent light, float scale)
    {
        try
        {
            if (light.Entity == null || Lit!.Invoke(light, null) is not true)
            {
                _dimmed.Remove(light); // (when it lights again, the game sends it as it is)
                return;
            }
            (_scale, _scaling) = (scale, scale < 0.999f);
            Update!.Invoke(light, null);
            if (scale < 0.999f)
                _dimmed.Add(light);
        }
        catch (Exception)
        {
            _dimmed.Remove(light); // a light that went away meanwhile
        }
        finally
        {
            _scaling = false;
        }
    }

    /// <summary>The lights of every ship near one of the openings.</summary>
    private List<LightRenderComponent> Near(IReadOnlyList<(Vector3D Centre, double Radius, double Tear)> tearing)
    {
        var lights = new List<LightRenderComponent>();
        var seen = new HashSet<Entity>();
        foreach (Entity grid in session.GetEntitiesOfType<CubeGridComponent>().ToList())
        {
            if (grid.Gone() || seen.Contains(grid) || !grid.Data.TryGet<WorldTransform>(out WorldTransform at))
                continue;
            if (!tearing.Any(t => (at.Position - t.Centre).Length() < t.Radius + Reach))
                continue;
            var ship = grid.Get<CubeGridComponent>();
            foreach (Entity part in ship.GetAllGridsInShip())
                seen.Add(part);
            seen.Add(grid);
            ship.VisitAllBlocksWithComponent<LightRenderComponent>(lights.Add);
        }
        return lights;
    }
}
