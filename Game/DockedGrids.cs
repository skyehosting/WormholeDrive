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

/// <summary>The rigid component of the pilot's grid. No rotor tops, passengers or loose craft.</summary>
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
        if (root.Gone() || root.TryGet<CubeGridComponent>() == null)
            return null;
        var candidates = grids.Where(g => !g.Gone()).ToDictionary(g => g.DEntity);
        if (candidates.Count < 2 || !candidates.ContainsKey(root.DEntity))
            return null;
        var result = new DockedGrids(root, Linked(session.Get<IPhysics>(), root.DEntity));
        var origin = root.Data.GetWorldTransform();
        foreach (var id in result._linked)
            if (id != root.DEntity && candidates.TryGetValue(id, out var grid))
                result._offsets.Add(grid, (RelativeTransform)WorldTransform.GetRelativeTransform(grid.Data.GetWorldTransform(), origin));
        return result._offsets.Count == 0 ? null : result;
    }

    private static HashSet<DEntity> Linked(IPhysics physics, DEntity root)
    {
        var found = new HashSet<DEntity> { root };
        var pending = new Queue<DEntity>();
        pending.Enqueue(root);
        while (pending.TryDequeue(out var id))
        {
            if (!physics.HasBody(id))
                continue;
            using Buffer<DEntity> neighbors = default;
            physics.GetDirectlyConnectedBodies<ISharedMotionConstraint>(id, neighbors);
            foreach (var other in neighbors)
                if (found.Add(other))
                    pending.Enqueue(other);
        }
        return found;
    }

    public bool Connected(Session session, bool exact = false)
    {
        if (_root.Gone() || !session.IsEntityInScene(_root))
            return false;
        var current = Linked(session.Get<IPhysics>(), _root.DEntity);
        if (exact && !current.SetEquals(_linked))
            return false;
        return _offsets.Keys.All(g => !g.Gone() && session.IsEntityInScene(g) && current.Contains(g.DEntity));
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
