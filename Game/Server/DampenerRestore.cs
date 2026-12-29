using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// After a world is loaded, switches back on the dampeners its save caught held off by a wormhole: of a ship being drawn in through an
/// opening, or of one just out and coasting clear of its exit. Neither was in a lane, so the trip journal can't put them right, and the
/// opening itself is not loaded again with the world. Left off, the ship would drift on for good at the speed it had. The gyros too, of a
/// ship that was held for its trip but not yet moved.
/// </summary>
internal sealed class DampenerRestore(Session session, IReadOnlyList<HeldOff> held)
{
    /// <summary>How long a grid may take to turn up in a world just loaded, in seconds. Not longer: it moves on meanwhile (<see cref="HeldOff.Reach"/>).</summary>
    private const double Patience = 3;

    private List<HeldOff> _waiting = held.ToList();
    private readonly int _all = held.Count;
    private readonly HashSet<Entity> _done = new();
    private double? _since;

    /// <summary>From the first update of the loaded world until each is found, or for <see cref="Patience"/> at the most; then never again.</summary>
    public void Tick(double now)
    {
        if (_waiting.Count == 0)
            return;
        _since ??= now;
        List<Entity> grids = session.GetEntitiesOfType<CubeGridComponent>().Where(g => !g.Gone() && !_done.Contains(g) && g.Data.TryGet<WorldTransform>(out _)).ToList();
        int?[] found = HeldOff.Match(_waiting, grids.Select(g => (Dampeners.Name(g), (Spot)g.Data.GetWorldTransform().Position)).ToList());
        var still = new List<HeldOff>();
        for (int n = 0; n < _waiting.Count; n++)
        {
            if (found[n] is not { } i)
            {
                still.Add(_waiting[n]);
                continue;
            }
            Entity grid = grids[i];
            _done.Add(grid);
            if (!_waiting[n].GyrosOnly && !grid.Data.Has<DampeningData>())
                grid.Data.Set(default(DampeningData));
            if (_waiting[n].GyrosOff is not { } off)
                continue;
            try
            {
                Gyros.LogStranded(Travellers.Of([grid]), off).Release();
            }
            catch (Exception ex)
            {
                Log.Write($"Not every gyro of {Dampeners.Name(grid)} could be switched back on after the load: {ex.Message}");
            }
        }
        _waiting = still;
        if (_waiting.Count > 0 && now - _since < Patience)
            return; // looked for again next update
        Log.Write($"The save caught {_all} grids held by a wormhole, going in or just out: {_done.Count} have their dampeners and gyros back as they were{(_waiting.Count > 0 ? $", {_waiting.Count} not found" : "")}.");
        _waiting = [];
    }
}
