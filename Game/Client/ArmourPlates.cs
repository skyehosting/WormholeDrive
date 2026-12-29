using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Components.Models;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// Moves the plates of a Prototech drive's armour (<see cref="ArmourBreath"/>, <see cref="PlateWay"/>). The game hangs them on the drive like every
/// part that moves, but it can only move parts by whether a block has power, not by what it does.
/// </summary>
/// <param name="heart">The middle of the ball they lie round, for a machine whose plates hold against what is in it (<see cref="PlateHold"/>).</param>
internal sealed class ArmourPlates(Entity block, double length, Vector3? heart)
{
    private const double LooksEvery = 0.5; // seconds: the game takes the parts away and brings them back as the block stops and starts

    private readonly ArmourBreath _breath = new();
    private readonly Dictionary<Entity, (RelativeTransform Shut, PlateWay Way, PlateHold? Hold)> _plates = [];
    private double _look = double.NegativeInfinity;
    private bool _lie = true;

    /// <param name="pressure">How hard it is pressed from inside (<see cref="CorePressure"/>).</param>
    /// <param name="seen">Whether the player could see it: else the plates go on breathing where they would be, but are not moved.</param>
    public void Move(Lamp lamp, double pressure, double now, bool seen)
    {
        _breath.Move(lamp, now);
        foreach ((_, _, PlateHold? hold) in _plates.Values)
            hold?.Move(pressure, now);
        if (!seen || _breath.Still && _lie || block.Gone())
            return;
        if (now - _look >= LooksEvery || now < _look)
            Look(now);
        _lie = _breath.Still;
        foreach ((Entity plate, (RelativeTransform shut, PlateWay way, PlateHold? hold)) in _plates)
            if (!plate.Gone())
            {
                double open = _breath.Open(Math.Clamp(0.5 + shut.Position.Z / length, 0, 1));
                (var at, var turned) = way.Open(shut.Position, shut.Orientation, open);
                if (hold != null)
                    (at, turned) = hold.Hold(at, turned, open, way.Lift);
                plate.Data.Set(new RelativeTransform(at, turned));
            }
    }

    /// <summary>All of them shut again, where the game hung them.</summary>
    public void LetGo()
    {
        foreach ((Entity plate, (RelativeTransform shut, _, _)) in _plates)
            if (!plate.Gone())
                plate.Data.Set(shut);
        _plates.Clear();
    }

    private void Look(double now)
    {
        _look = now;
        foreach (Entity gone in _plates.Keys.Where(p => p.Gone()).ToList())
            _plates.Remove(gone);
        foreach (Entity part in block.TryGetDirectChilds())
            if (!_plates.ContainsKey(part) && part.TryGet<ModelComponent>() is { } model && PlateTable.Ways.TryGetValue(model.Definition.Guid, out PlateWay way))
            {
                RelativeTransform shut = HungPart.OnBlock(part.Data);
                _plates[part] = (shut, way, heart is { } middle ? new PlateHold(shut.Position - middle, shut.Orientation) : null);
            }
    }
}
