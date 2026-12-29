using System.Reflection;
using HarmonyLib;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Game.Multiplayer;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// On a player's side: a ship that is to jump, docked to others that the game moves as one body with it, waits until all of them have word
/// of their jump, so that they go in one step (see <see cref="OneJump"/>). Whoever stands aboard waits with their ship. Most have word at once,
/// and nothing waits.
/// </summary>
internal static class JumpTogether
{
    /// <summary>Metres from the middle of a ship within which somebody is taken to be aboard, and milliseconds after which one that waited no longer does (it is gone).</summary>
    private const double Aboard = 200, Fresh = 250;

    private static readonly Func<SessionComponent, Session> WorldOf = AccessTools.MethodDelegate<Func<SessionComponent, Session>>(AccessTools.PropertyGetter(typeof(SessionComponent), "Session"));
    private static readonly Lazy<Func<DEntityContext, IPhysics, IReadOnlyList<DEntity>>> OneBody = new(Bind);
    private static readonly Dictionary<DEntity, (int Steps, Vector3D At, bool Alone, long Last)> Waiting = [];
    private static volatile bool _failed, _any; // (whether any waits: asked for everything that moves, every step)

    /// <summary>Whether something stays where it is for this step. Asked right before the game puts it to the newest place it was told; several can be asked at a time.</summary>
    /// <param name="it">A ship, or whoever is aboard one.</param>
    /// <param name="told">What the server has said of it.</param>
    /// <param name="all">And of everything else.</param>
    /// <param name="carriers">What each is carried by.</param>
    public static bool Waits(SessionComponent asked, DEntity it, Vector3D at, in MotionHistory told, in ReadOnlyEntityData<MotionHistory> all, in ReadOnlyEntityData<MotionParent> carriers)
    {
        Vector3D next = told.Newest.Transform.Position;
        if (_failed || told.Newest.ServerTime == TimeSpan.Zero || !OneJump.Jumps(at, next))
        {
            if (_any)
                Forget(it); // (something else took it there meanwhile, as SE2 Online does)
            return false;
        }
        int late;
        bool alone;
        try
        {
            Session world = WorldOf(asked);
            DEntity[] others = Others(world, it, in carriers);
            alone = others.Length == 0;
            late = Unaware(others, at, next, in all);
            // Somebody aboard a ship that waits, wherever on it, waits as long as it does.
            if (alone && _any)
                foreach (DEntity ship in WaitingAbout(at))
                    late += Unaware([ship, .. Others(world, ship, in carriers)], at, next, in all);
        }
        catch (Exception ex) // the game's own work goes on whatever happens here
        {
            if (!_failed)
                Log.Write($"Docked: can't see which ships are one body here, so they jump as word of each comes: {ex.GetBaseException().Message}");
            _failed = true;
            return false;
        }
        lock (Waiting)
        {
            int steps = Waiting.TryGetValue(it, out var before) && Environment.TickCount64 - before.Last < Fresh ? before.Steps : 0;
            if (late > 0 && steps < OneJump.Patience)
            {
                Waiting[it] = (steps + 1, at, alone, Environment.TickCount64);
                _any = true;
                return true;
            }
            if (steps > 0)
                Log.Write(late == 0
                    ? $"Docked: {it} waited {steps} steps for word of the jump of what it is docked to or aboard; now they jump as one."
                    : $"Docked: {it} waited {steps} steps, and {late} it is docked to or aboard still have no word of the jump: it goes alone.");
        }
        if (_any)
            Forget(it);
        return false;
    }

    private static void Forget(DEntity it)
    {
        lock (Waiting)
            if (Waiting.Remove(it))
                _any = Waiting.Count > 0;
    }

    /// <summary>The ships near a place that waited just now.</summary>
    private static DEntity[] WaitingAbout(Vector3D at)
    {
        lock (Waiting)
            return [.. Waiting.Where(w => !w.Value.Alone && Environment.TickCount64 - w.Value.Last < Fresh && Vector3D.DistanceSquared(w.Value.At, at) < Aboard * Aboard).Select(w => w.Key)];
    }

    /// <summary>All that is one body with it, and what a hinged part hangs on.</summary>
    private static DEntity[] Others(Session world, DEntity it, in ReadOnlyEntityData<MotionParent> carriers)
    {
        IPhysics physics = world.Get<IPhysics>();
        IEnumerable<DEntity> With(DEntity one) => OneBody.Value(new DEntityContext(world.Scene, one), physics).Append(one);
        return [.. With(it).Concat(carriers.TryReadFrom(it, out MotionParent on) ? With(on.Parent) : []).Distinct().Where(o => o != it)];
    }

    /// <summary>How many of these have no word yet of a jump from one place to another.</summary>
    private static int Unaware(DEntity[] these, Vector3D at, Vector3D next, in ReadOnlyEntityData<MotionHistory> all)
    {
        int late = 0;
        foreach (DEntity one in these)
            if (all.TryReadFrom(one, out MotionHistory its) && its.Newest.ServerTime != TimeSpan.Zero && !OneJump.Knows(at, next, its.Newest.Transform.Position))
                late++;
        return late;
    }

    private static Func<DEntityContext, IPhysics, IReadOnlyList<DEntity>> Bind()
    {
        Type shared = typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok.MotionSharing.SharedMotionData", true)!;
        return (Func<DEntityContext, IPhysics, IReadOnlyList<DEntity>>)typeof(JumpTogether).GetMethod(nameof(Create), BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(shared).Invoke(null, null)!;
    }

    /// <summary>Who the game moves as one body with a ship. It is only read, while the game has nothing of it to change.</summary>
    private static Func<DEntityContext, IPhysics, IReadOnlyList<DEntity>> Create<TShared>() where TShared : unmanaged
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo number = typeof(TShared).GetField("GroupIndex", Any) ?? throw new MissingFieldException("SharedMotionData.GroupIndex");
        PropertyInfo joins = typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok.HavokSessionComponent", true)!.GetProperty("SharedMotion", Any) ?? throw new MissingMemberException("HavokSessionComponent.SharedMotion");
        FieldInfo groups = joins.PropertyType.GetField("_groups", Any) ?? throw new MissingFieldException("MultiEntitySharedMotionSessionComponent._groups");
        PropertyInfo one = groups.FieldType.GetProperty("Item", Any) ?? throw new MissingMemberException("FreeList.Item");
        Type group = one.PropertyType.IsByRef ? one.PropertyType.GetElementType()! : one.PropertyType;
        FieldInfo bodies = group.GetField("Bodies", Any) ?? throw new MissingFieldException("MultiEntitySharedMotionGroupInfo.Bodies");
        return (ship, physics) =>
        {
            if (!ship.TryGet<TShared>(out var its) || joins.GetValue(physics) is not { } joined)
                return [];
            var all = (Set<DEntity>)bodies.GetValue(one.GetValue(groups.GetValue(joined), [number.GetValue(its)]))!;
            var found = new List<DEntity>(all.Count);
            foreach (DEntity body in all)
                found.Add(body);
            return found;
        };
    }
}
