using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>What lives in and round the ball of a station machine, on this player's screen: how hard it works, the rings, the light it throws and the lightning that feeds it.</summary>
internal sealed class LiveCore(Entity block, DriveCore core) : IDisposable
{
    private const double LightsWithin = 120;    // m: from further off neither its light nor its lightning is made out
    private const float Strong = 45;            // how strongly it lights what is near while it works
    private const float Flash = 70;             // and a bolt of its lightning
    private const int Bolts = 6;

    private const double Heaves = 0.5;          // how much brighter it burns under full pressure

    private readonly CorePower _power = new();
    private readonly CorePressure _pressure = new();
    private readonly GimbalRings _rings = new(block);
    private readonly CoreArcs _arcs = new(core, new Random());
    private CoreLight? _light;
    private Bolts? _bolts;
    private Lamp? _drawnFor;

    /// <summary>How bright the ball burns, 0 to 1.</summary>
    public double Shown => _power.Shown(Pressure);
    /// <summary>How hard the wormhole in it presses against what holds it.</summary>
    public double Pressure => _pressure.Now;

    /// <param name="passed">A ship goes through the gate it holds open.</param>
    /// <param name="seen">Near enough to see its parts move, and not behind the camera.</param>
    /// <param name="away">How far the camera is from it, in metres.</param>
    /// <param name="lightning">What bolts are drawn with; null: they can't be, here.</param>
    public void Move(Lamp lamp, bool passed, double now, bool seen, double away, EffectSettings? lightning)
    {
        _power.Move(lamp, now);
        _pressure.Move(lamp, passed, now);
        _rings.Move(lamp, Pressure, now, seen);
        if (away > LightsWithin || block.Gone())
        {
            PutOut();
            return;
        }
        WorldTransform here = block.Data.GetWorldTransform();
        ColorLinear colour = Colour(lamp);
        (_light ??= new CoreLight()).Show(new WorldTransform(here.Position + Vector3D.Transform((Vector3D)core.Heart, here.Orientation), here.Orientation), colour * (Strong * (float)((_power.Now * _power.Now + 0.04 * _power.Now) * (1 + Heaves * Pressure))));
        (Vector3 From, Vector3 To)? bolt = _arcs.Next(lamp, Pressure, now);
        if (lightning == null)
            return;
        if (lamp != _drawnFor)
        {
            _bolts?.Dispose();                  // (their colour is the state's)
            (_bolts, _drawnFor) = (new Bolts(lightning, Bolts, colour * Flash), lamp);
        }
        if (bolt is var (from, to) && seen)
            _bolts!.Strike(now, from, to);
        _bolts!.Tick(now, here);
    }

    /// <summary>The rings hang again as the game hung them, and nothing is lit.</summary>
    public void LetGo()
    {
        _rings.LetGo();
        PutOut();
    }

    /// <summary>As the lamps have it (DriveLight.hlsl, ColourOf).</summary>
    private static ColorLinear Colour(Lamp lamp) => lamp switch
    {
        Lamp.Ready => new ColorLinear(0.10f, 0.42f, 1f, 1f),
        Lamp.Active => new ColorLinear(1f, 0.36f, 0.07f, 1f),
        Lamp.Recharging => new ColorLinear(1f, 0.06f, 0.03f, 1f),
        _ => default,
    };

    private void PutOut()
    {
        _light?.Dispose();
        _bolts?.Dispose();
        (_light, _bolts, _drawnFor) = (null, null, null);
    }

    public void Dispose() => LetGo();
}
