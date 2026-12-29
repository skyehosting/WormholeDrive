using System.Runtime.CompilerServices;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using SE2Core;

namespace WormholeDrive.Game;

// In-process only. The client uses the paired entity as an opaque key; it must
// never follow it into a live server scene on the client or renderer thread.
internal sealed class DockReport
{
    internal readonly record struct Pose(long Trip, long Clock, WorldTransform At, DEntity AnchorId,
        bool Clear, Vector3 Velocity, int GridCount, WorldTransform Target);

    private sealed class Slot { public Pose? Value; }
    private static readonly ConditionalWeakTable<Entity, Slot> Latest = new();
    private readonly (Entity Body, Slot Slot)[] _tracked;
    private readonly DockCheck _check;
    private readonly DockedGrids _grids;
    public long Trip { get; }
    public Entity Root => _check.Root;

    public DockReport(long trip, DockedGrids grids, IEnumerable<Entity> crew, double now)
    {
        Trip = trip;
        _grids = grids;
        _check = new DockCheck(grids, now);
        _tracked = grids.Members.Concat(crew).Distinct().Select(e =>
            (e, Latest.GetValue(e, _ => new Slot()))).ToArray();
    }

    internal static Pose? Read(Entity? key, long trip)
    {
        if (key == null || !Latest.TryGetValue(key, out var slot))
            return null;
        lock (slot)
            return slot.Value?.Trip == trip ? slot.Value : null;
    }

    public bool Finished(Session session, double now, IReadOnlyCollection<Entity> passing, bool emerging)
    {
        try
        {
            if (_check.Finished(session, now) || Root.Gone())
                return true;
            var anchor = Root.Data.GetWorldTransform();
            long clock = Environment.TickCount64;
            bool clear = !emerging && (passing.Count == 0 || !_tracked.Any(item => passing.Contains(item.Body)));
            for (int i = 0; i < _tracked.Length; i++)
            {
                var (body, slot) = _tracked[i];
                if (body.Gone() || !session.IsEntityInScene(body))
                    continue;
                bool movingBody = body.Data.TryGet<RigidBodyData>(out var motion);
                var pose = new Pose(Trip, clock, body.Data.GetWorldTransform(), Root.DEntity, clear, motion.LinearVelocity,
                    movingBody && i < _grids.Count ? _grids.Count : 0, _grids.Destination(body, anchor, anchor));
                lock (slot)
                    slot.Value = pose;
            }
        }
        catch (Exception ex)
        {
            Log.Write($"Trip {Trip} dock pose publisher stopped: {ex.Message}");
            return true;
        }
        return false;
    }
}
