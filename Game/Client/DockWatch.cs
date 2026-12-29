using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// For ships that come out beside where they were docked (pull request 3): measures, in this player's game only, where everything
/// docked or locked to their ship sits before a trip and for half a minute after it, and says in the log what has shifted. Nothing is
/// changed. It sees where the game has a ship, not where its colliders are.
/// </summary>
internal sealed class DockWatch
{
    private const double Every = 1; // seconds between looks before a trip

    private Dictionary<Entity, RelativeTransform> _before = [];
    private Entity? _lead;
    private double _next = double.NegativeInfinity, _outAt = double.NaN;
    private int _looks;
    private bool _riding, _failed;

    /// <summary>Once a frame.</summary>
    /// <param name="followed">What the player's view goes with: their ship, or they themselves.</param>
    public void Tick(Entity? followed, bool riding, double now)
    {
        if (_failed)
            return;
        try
        {
            if (riding != _riding)
            {
                _riding = riding;
                (_outAt, _looks) = (riding || _before.Count == 0 ? double.NaN : now, 0);
            }
            if (riding)
                return;
            if (!double.IsNaN(_outAt))
            {
                if (now - _outAt >= DockShift.Looks[_looks])
                    Compare(now - _outAt);
            }
            else if (now >= _next || now < _next - 2 * Every)
            {
                _next = now + Every;
                Remember(followed);
            }
        }
        catch (Exception ex)
        {
            _failed = true;
            Log.Write($"Dock watch: can't look at docked ships here, so it stops: {ex.Message}");
        }
    }

    private void Remember(Entity? lead)
    {
        _lead = lead;
        _before = [];
        if (lead == null || lead.Gone() || lead.TryGet<CubeGridComponent>() is not { } ship)
            return;
        foreach (Entity on in ship.GetAllGridsInShip().Concat(ShipsAbout.LockedTo(lead)).Distinct())
            if (on != lead && !on.Gone())
                _before[on] = Seat(on, lead);
    }

    private void Compare(double since)
    {
        if (_lead == null || _lead.Gone())
        {
            _outAt = double.NaN;
            return;
        }
        var off = _before.Where(b => !b.Key.Gone()).Select(b => (Was: b.Value, Is: Seat(b.Key, _lead)))
            .Select(s => DockShift.Between(s.Was.Position, s.Was.Orientation, s.Is.Position, s.Is.Orientation)).ToList();
        var shifted = off.Where(DockShift.Shifted).ToList();
        Log.Write(shifted.Count == 0
            ? $"Dock watch: {since:0} s after the exit, {off.Count(o => o.Metres < DockShift.Gone)} docked or hinged grids sit where they sat."
            : $"Dock watch: {since:0} s after the exit, {shifted.Count} of {off.Count} docked or hinged grids have SHIFTED (a hinge or rotor that turned counts too): {string.Join("; ", shifted.Take(8).Select(o => $"{o.Metres:0.00} m, {o.Degrees:0.0} degrees"))}.");
        if (++_looks >= DockShift.Looks.Length)
            _outAt = double.NaN;
    }

    private static RelativeTransform Seat(Entity one, Entity lead) => (RelativeTransform)WorldTransform.GetRelativeTransform(one.Data.GetWorldTransform(), lead.Data.GetWorldTransform());
}
