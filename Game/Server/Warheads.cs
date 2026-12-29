using System.Reflection;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.Weapons;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Armed warheads and wormholes. One that is armed goes off just after the horizon has taken it in; one that is counting down
/// travels like anything else, until its time is up. Wherever it goes off, in an opening or in the tunnel, the wormhole collapses.
/// </summary>
internal sealed class Warheads(Session session, Blasts blasts)
{
    private sealed class Seen(TimerExplosiveBlockComponent warhead)
    {
        public TimerExplosiveBlockComponent Warhead { get; } = warhead;
        public Vector3D At;
        /// <summary>The wormhole whose tunnel it is in, and since when.</summary>
        public Wormhole? In;
        public double Since;
    }

    private const double LookEvery = 0.25, Fuse = 0.3, Near = 25;
    // (The one with the fewest parameters, without throwing if a patch adds another: else the whole server side would stop.)
    private static readonly MethodInfo? GoOff = typeof(ExplosiveBlockComponent).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
        .Where(m => m.Name == "DestroyAndExplode" && m.GetParameters().Length == 0).FirstOrDefault();
    private readonly Dictionary<Entity, Seen> _seen = new();
    private double _lookedAt;

    /// <summary>A wormhole that can't take it.</summary>
    public event Action<Wormhole, string>? Collapse;

    /// <param name="tunnel">Whose tunnel a lane is, now.</param>
    public void Tick(IReadOnlyList<Wormhole> holes, Func<int, Wormhole?> tunnel, double now)
    {
        foreach (Vector3D at in blasts.Great.ToList())
            if (Opening([.. holes.Where(h => !h.Closing)], at) is { } hit) // (a core that burst has closed its own wormhole already: those inside arrive)
                Collapse?.Invoke(hit, "The wormhole collapsed in the blast.");
        blasts.Great.Clear();
        if (holes.Count == 0)
        {
            _seen.Clear();
            return;
        }
        if (now - _lookedAt >= LookEvery || now < _lookedAt)
        {
            _lookedAt = now;
            foreach (Entity e in session.GetEntitiesOfType<TimerExplosiveBlockComponent>())
                if (!e.Gone() && !_seen.ContainsKey(e) && e.Get<TimerExplosiveBlockComponent>() is { Armed: true } armed)
                    _seen[e] = new Seen(armed);
        }
        foreach ((Entity e, Seen one) in _seen.ToList())
        {
            if (e.Gone())
            {
                _seen.Remove(e);
                if (!GoesOnElsewhere(one.At))
                    WentOff(holes, one);
                continue;
            }
            if (!one.Warhead.Armed)
            {
                _seen.Remove(e);
                continue;
            }
            if (PlaceOf(e) is not { } at)
                continue; // it is just going off: gone in a moment, and where it was last counts
            one.At = at;
            int lane = TransitLanes.LaneAt(at);
            Wormhole? hole = lane >= 0 ? tunnel(lane) : null;
            if (hole != one.In)
                (one.In, one.Since) = (hole, now);
            if (hole == null || one.Warhead.CountdownActive || now - one.Since < Fuse || GoOff == null)
                continue;
            _seen.Remove(e);
            GoOff.Invoke(one.Warhead, null);
            WentOff(holes, one);
        }
    }

    /// <summary>Where a warhead is: by the ship it is built into, since a block has no place in the world of its own.</summary>
    private static Vector3D? PlaceOf(Entity warhead) =>
        warhead.TryGet<CubeBlockComponent>()?.Grid?.Entity is { } grid && !grid.Gone() && grid.Data.Has<WorldTransform>() ? warhead.Data.GetWorldTransform().Position : null;

    /// <summary>A ship that breaks in two takes its warheads along as new ones, in the same place: that is no blast.</summary>
    private bool GoesOnElsewhere(Vector3D at) => session.GetEntitiesOfType<TimerExplosiveBlockComponent>().Any(o =>
        !o.Gone() && !_seen.ContainsKey(o) && PlaceOf(o) is { } there && (there - at).Length() < 8 && o.Get<TimerExplosiveBlockComponent>().Armed);

    private void WentOff(IReadOnlyList<Wormhole> holes, Seen one)
    {
        if ((one.In ?? Opening(holes, one.At)) is not { } hole)
            return;
        Log.Write($"A warhead went off in {(one.In != null ? "the tunnel" : "an opening")} of wormhole {hole.Id}: it collapses.");
        Collapse?.Invoke(hole, "A warhead has collapsed the wormhole.");
    }

    private static Wormhole? Opening(IReadOnlyList<Wormhole> holes, Vector3D at) =>
        holes.FirstOrDefault(h => h.Mouths.Where(m => !m.Waiting).Any(m =>
        {
            double depth = m.Door.Depth(at), across = (at - m.Door.Centre - m.Door.Axis * depth).Length();
            return Math.Abs(depth) < Near + Doorway.Deep(m.Cycle.Radius) && across < m.Cycle.Radius + Near;
        }));
}
