using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Components.Models;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Turns the rings of a station machine and the ball in them (<see cref="Gimbal"/>). The game hangs them on the block like every part that moves,
/// but it can only turn parts evenly, by whether a block has power, not by what it does.
/// </summary>
internal sealed class GimbalRings(Entity block)
{
    private const double LooksEvery = 0.5; // seconds: the game takes the parts away and brings them back as the block stops and starts

    private readonly Dictionary<Entity, (RelativeTransform Hung, GimbalPart Part)> _parts = [];
    private Gimbal? _gimbal;
    private double _look = double.NegativeInfinity;
    private bool _lie = true;

    /// <param name="pressure">How hard the wormhole in the ball presses (<see cref="CorePressure"/>).</param>
    /// <param name="seen">Whether the player could see it: else they turn on where they would be, but are not moved.</param>
    public void Move(Lamp lamp, double pressure, double now, bool seen)
    {
        if (block.Gone())
            return;
        if (now - _look >= LooksEvery || now < _look)
            Look(now);
        if (_gimbal == null)
            return;
        _gimbal.Move(lamp, now, pressure);
        if (!seen || _gimbal.Still && _lie)
            return;
        _lie = _gimbal.Still;
        foreach ((Entity part, (RelativeTransform hung, GimbalPart which)) in _parts)
            if (!part.Gone())
            {
                (Vector3 at, Quaternion lies) = _gimbal.Stand(which, hung.Position, hung.Orientation);
                part.Data.Set(new RelativeTransform(at, lies));
            }
    }

    /// <summary>All of them again as the game hung them.</summary>
    public void LetGo()
    {
        foreach ((Entity part, (RelativeTransform hung, _)) in _parts)
            if (!part.Gone())
                part.Data.Set(hung);
        _parts.Clear();
        _gimbal = null;
    }

    /// <summary>What is new hangs as it was made. Every ring's place depends on the others': so they turn from the beginning again, and only while all are there.</summary>
    private void Look(double now)
    {
        _look = now;
        bool others = false;
        foreach (Entity gone in _parts.Keys.Where(p => p.Gone()).ToList())
            others |= _parts.Remove(gone);
        foreach (Entity part in block.TryGetDirectChilds())
            if (!_parts.ContainsKey(part) && part.TryGet<ModelComponent>() is { } model && GimbalTable.Parts.TryGetValue(model.Definition.Guid, out GimbalPart which))
            {
                _parts[part] = (HungPart.OnBlock(part.Data), which);
                others = true;
            }
        if (!others)
            return;
        _gimbal = Hung(GimbalPart.Outer) is { } outer && Hung(GimbalPart.Middle) is { } middle && Hung(GimbalPart.Inner) is { } inner && Hung(GimbalPart.Ball) is { } ball ? new Gimbal(outer, middle, inner, ball) : null;
        _lie = true;
    }

    private Quaternion? Hung(GimbalPart which)
    {
        foreach ((RelativeTransform hung, GimbalPart part) in _parts.Values)
            if (part == which)
                return hung.Orientation;
        return null;
    }
}
