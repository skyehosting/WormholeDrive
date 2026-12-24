using System.Reflection;
using Keen.VRage.Core;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Colliders;

namespace WormholeDrive.Game.Client;

// A large grid's query geometry lives on separate Havok bodies sharing
// its motion. Obtain the grid-local poses from the same provider SE2 uses
// when moving a grid. Never include attached triggers or rebuild entities.
internal static class DockSections
{
    private delegate void Collect<TId>(BufferReference<(RelativeTransform, TId)> parts) where TId : unmanaged;

    private static class Access<TProxy, TId> where TProxy : unmanaged where TId : unmanaged
    {
        private static readonly FieldInfo State = typeof(TProxy).GetField("MultiPartState")!;
        private static readonly MethodInfo Resolve = State.FieldType.GetMethod("GetValueOrDefault", Type.EmptyTypes)!;
        private static readonly MethodInfo Provider = Resolve.ReturnType.GetMethod("GetPartProvider")!;
        private static readonly object Large = Enum.Parse(Provider.GetParameters()[0].ParameterType, "LargeCollider");
        private static readonly PropertyInfo Pending = Provider.ReturnType.GetProperty("IsPendingUpdates")!;
        private static readonly MethodInfo Parts = Provider.ReturnType.GetMethod("CollectBodiesForStaticMove")!;

        internal static void Read(TProxy proxy, IPhysicsCollider collider, BufferReference<(RelativeTransform, TId)> parts)
        {
            var state = Resolve.Invoke(State.GetValue(proxy), null);
            var provider = state == null ? null : Provider.Invoke(state, [Large]);
            if (provider == null || Pending.GetValue(provider) is not false ||
                !ReferenceEquals(provider.GetType().GetProperty("Collider")?.GetValue(provider), collider))
                throw new InvalidOperationException("Grid collider unavailable or being modified");
            Parts.CreateDelegate<Collect<TId>>(provider)(parts);
        }
    }

    internal static bool Refresh<TProxy, TId>(IPhysics physics, Entity[] grids, RelativeTransform[] roots,
        Func<int, TId, RelativeTransform> read, Action<int, TId, RelativeTransform> write, Func<int, TId> main)
        where TProxy : unmanaged where TId : unmanaged
    {
        var ids = new HashSet<TId>();
        var sections = new List<(int Grid, TId Id, RelativeTransform Old, RelativeTransform Goal)>();
        // Include the parents as read-only anchors. A section must never
        // drag its parent, even when this is the only misplaced section.
        for (int i = 0; i < grids.Length; ++i)
        {
            var id = main(i);
            if (!ids.Add(id)) throw new InvalidOperationException("Duplicate grid body");
            sections.Add((i, id, roots[i], roots[i]));
        }
        for (int i = 0; i < grids.Length; ++i)
        {
            var grid = grids[i];
            if (!grid.Data.TryGet<TProxy>(out var proxy))
                throw new InvalidOperationException("Missing section proxy");
            using Buffer<(RelativeTransform, TId)> parts = default;
            Access<TProxy, TId>.Read(proxy, physics.GetBodyCollider(grid.DEntity), parts);
            if (parts.Count == 0) throw new InvalidOperationException("Empty grid collider");
            foreach (var (section, id) in parts.Data)
            {
                if (!ids.Add(id)) throw new InvalidOperationException("Duplicate grid section");
                var old = read(i, id);
                var goal = DockPlacement.SectionOffset(section, roots[i], old);
                if (goal.Equals(old)) continue;
                sections.Add((i, id, old, goal));
            }
        }

        // Commit in the common motion frame. Reuse the bounded write,
        // readback and rollback checks without ever moving the main bodies.
        int changed = sections.Count - grids.Length;
        if (changed > 0)
        {
            var before = sections.Select(p => p.Old * WorldTransform.Identity).ToArray();
            var goals = sections.Select(p => p.Goal * WorldTransform.Identity).ToArray();
            DockPlacement.Commit(before, goals,
                i => read(sections[i].Grid, sections[i].Id) * WorldTransform.Identity,
                (i, target) =>
                {
                    var p = sections[i];
                    write(p.Grid, p.Id, target.Equals(before[i]) ? p.Old : p.Goal);
                });
        }
        return changed > 0;
    }
}
