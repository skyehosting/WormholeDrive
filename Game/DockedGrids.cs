using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Constraints.Data;
using WormholeDrive.Rules;

namespace WormholeDrive.Game;

/// <summary>
/// The rigid component of the pilot's grid: what hangs on it by connectors, and on that again. No passengers or loose craft. Nor what
/// is on a rotor, hinge or piston, although the game moves those as one with the ship too while they are locked: their place may
/// change on the way, and that is no drift.
/// </summary>
internal sealed class DockedGrids
{
    private readonly Entity _root;
    private readonly HashSet<DEntity> _linked;
    private readonly Dictionary<Entity, RelativeTransform> _offsets = new();
    private DockedGrids(Entity root, HashSet<DEntity> linked) => (_root, _linked) = (root, linked);
    public int Count => _offsets.Count + 1;
    public Entity Root => _root;
    public IEnumerable<Entity> Members => _offsets.Keys.Prepend(_root);

    internal static DockedGrids? Capture(Session session, Entity root, IEnumerable<Entity> grids)
    {
        if (!root.InWorld(session) || root.TryGet<CubeGridComponent>() == null)
            return null;
        var candidates = grids.Where(g => g.InWorld(session)).ToDictionary(g => g.DEntity);
        if (candidates.Count < 2 || !candidates.ContainsKey(root.DEntity))
            return null;
        var result = new DockedGrids(root, Linked(session.Get<IPhysics>(), root, candidates));
        var origin = root.Data.GetWorldTransform();
        foreach (var id in result._linked)
            if (id != root.DEntity && candidates.TryGetValue(id, out var grid))
                result._offsets.Add(grid, (RelativeTransform)WorldTransform.GetRelativeTransform(grid.Data.GetWorldTransform(), origin));
        return result._offsets.Count == 0 ? null : result;
    }

    private static HashSet<DEntity> Linked(IPhysics physics, Entity root, IReadOnlyDictionary<DEntity, Entity> candidates)
    {
        var found = new HashSet<DEntity> { root.DEntity };
        var pending = new Queue<Entity>();
        var docks = new Dictionary<DEntity, HashSet<DEntity>>();
        HashSet<DEntity> DocksOf(Entity grid) => docks.TryGetValue(grid.DEntity, out var known) ? known : docks[grid.DEntity] = OnConnectors(grid);
        pending.Enqueue(root);
        while (pending.TryDequeue(out var grid))
        {
            if (!physics.HasBody(grid.DEntity))
                continue;
            using Buffer<DEntity> neighbors = default;
            physics.GetDirectlyConnectedBodies<ISharedMotionConstraint>(grid.DEntity, neighbors);
            foreach (var other in neighbors)
                if (!found.Contains(other) && candidates.TryGetValue(other, out var next) && !next.Gone() &&
                    (DocksOf(grid).Contains(other) || DocksOf(next).Contains(grid.DEntity)))
                {
                    found.Add(other);
                    pending.Enqueue(next);
                }
        }
        return found;
    }

    /// <summary>The grids that hang on this one's connectors.</summary>
    private static HashSet<DEntity> OnConnectors(Entity grid)
    {
        var on = new HashSet<DEntity>();
        foreach (CubeBlockComponent? block in grid.Get<CubeGridComponent>().CubeBlockStorage.GetAllCubeBlocks())
            if (block?.Entity is { } entity && !entity.Gone() && entity.TryGet<ConnectorComponent>() is { ConnectedEntity: { } far } dock && !far.Gone())
                on.Add(dock.GetConnectedRoot().DEntity);
        return on;
    }

    public bool Connected(Session session, bool exact = false)
    {
        if (_root.Gone() || !session.IsEntityInScene(_root))
            return false;
        var current = Linked(session.Get<IPhysics>(), _root, Members.Where(g => g.InWorld(session)).ToDictionary(g => g.DEntity));
        if (exact && !current.SetEquals(_linked))
            return false;
        return _offsets.Keys.All(g => !g.Gone() && session.IsEntityInScene(g) && current.Contains(g.DEntity));
    }

    /// <summary>How far the one that is furthest off is from the place it had, against the ship: in metres, and in degrees.</summary>
    public (double Metres, double Degrees) Off()
    {
        (double Metres, double Degrees) most = default;
        if (_root.Gone())
            return most;
        var root = _root.Data.GetWorldTransform();
        foreach (var (grid, sat) in _offsets)
        {
            if (grid.Gone())
                continue;
            var sits = (RelativeTransform)WorldTransform.GetRelativeTransform(grid.Data.GetWorldTransform(), root);
            var off = DockShift.Between(sat.Position, sat.Orientation, sits.Position, sits.Orientation);
            most = (Math.Max(most.Metres, off.Metres), Math.Max(most.Degrees, off.Degrees));
        }
        return most;
    }

    public bool SameMembers(DockedGrids other) => _root == other._root && Count == other.Count &&
        _offsets.Keys.All(other._offsets.ContainsKey);

    public WorldTransform Destination(Entity member, WorldTransform anchor, WorldTransform fallback) =>
        _offsets.TryGetValue(member, out var offset) ? offset * anchor : fallback;
}

// Check the original links at decreasing frequency until the exit has settled.
internal sealed class DockCheck(DockedGrids grids, double start)
{
    private int _sample;
    public Entity Root => grids.Root;

    public bool Finished(Session session, double now)
    {
        if (session.IsUnloading || now < start)
            return true;
        if (now - start < Docking.Samples[_sample])
            return false;
        return ++_sample == Docking.Samples.Length || !grids.Connected(session);
    }
}
