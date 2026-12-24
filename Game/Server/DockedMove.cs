using System.Reflection;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Data;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>Queue exactly one crossing for a docked assembly. Only pose and motion writes
/// run inside the physics sequence. Trip bookkeeping remains in Session.Update.</summary>
internal sealed class DockedMove(DockedGrids assembly, double queuedAt, Action<double>? landed)
{
    public DockedGrids Assembly => assembly;
    public Action<double>? Landed => landed;
    public bool Done { get; private set; }
    public Exception? Failure { get; private set; }
    private bool _cancelled;
    public void Cancel() => _cancelled = true;

    public bool Waiting(double now)
    {
        if (Done)
            return false;
        if (now - queuedAt is >= 0 and < 1)
            return true;
        Cancel();
        Failure = new TimeoutException("The shared-motion phase did not run in time.");
        return false;
    }

    private const BindingFlags InstanceField = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly FieldInfo? Current = typeof(Scene).GetField("_currentJobGroupIndex", InstanceField);

    // Resolve the group from this scene's actual job order. Never assume that an index
    // from another world, a client scene or a previous version is still correct.
    internal static int Resolve(Scene scene)
    {
        Type Phase(string name) => typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok." + name, true)!;
        int Before(string name) => scene.GetSequenceIndicesOf(Phase(name)).End;
        int After(string name) => scene.GetSequenceIndicesOf(Phase("PhysicsUpdate+On" + name)).Begin;
        if (Current?.FieldType != typeof(int) ||
            typeof(Scene).GetField("_jobGroupNames", InstanceField)?.GetValue(scene) is not string[] names)
            return -1;
        return Docking.Slot(Before("PhysicsUpdate+OnProcessSharedMotionChanges"), names.Length,
            [Before("PhysicsUpdate+OnProcessMotionTypeChanges"), Before("Constraints.HavokConstraintManager+OnUpdateSharedMotionConstraints")],
            [After("CollectMutatedBodies"), After("UpdateStaticBodyClusters"), After("UpdateBodyClusters"),
             After("CollectDataForBodies"), After("CollectMassProperties"), After("CollectChangesForDynamicBodies"),
             After("CollectDataForDynamicBodies"), After("ApplyDataForSharedMotionDynamicBodies"),
             After("ApplySharedMotionImpulses"), After("Step")]);
    }

    internal static bool CanWrite(Session session, Scene scene, int slot) =>
        Docking.CanWrite(ReferenceEquals(session.Scene, scene), session.IsUnloading,
            scene.IsCurrentThreadDCS(), slot, Current!.GetValue(scene) is int index ? index : -1);

    public WorldTransform Queue(Session session, Travellers group, WorldTransform from, WorldTransform to,
        Vector3 velocity, IReadOnlyCollection<Entity>? adrift)
    {
        var scene = session.Scene;
        int slot = Resolve(scene);
        if (slot < 0)
            throw new InvalidOperationException("Cannot identify the shared-motion phase of this scene.");
        var target = (RelativeTransform)WorldTransform.GetRelativeTransform(group.Root.Data.GetWorldTransform(), from) * to;
        var members = group.Members.Where(e => !e.Gone() && e.Data.Has<WorldTransform>()).ToArray();
        new Scene.DCSToken(scene, slot).OnCompleted(() =>
        {
            if (_cancelled || Done)
                return;
            try
            {
                if (!CanWrite(session, scene, slot))
                    throw new InvalidOperationException("Stale or out-of-phase docked crossing.");
                if (!members.All(e => !e.Gone() && session.IsEntityInScene(e)) ||
                    DockedGrids.Capture(session, group.Root, group.Grids) is not { } live || !assembly.SameMembers(live))
                    throw new InvalidOperationException("Dock or passenger changed before crossing.");
                Apply(group, members, target, velocity, adrift);
            }
            catch (Exception ex) { Failure = ex; }
            finally { Done = true; }
        });
        return target;
    }

    private readonly record struct Pose(Entity Entity, WorldTransform Before, WorldTransform After,
        RigidBodyData? Previous, RigidBodyData Motion);

    private void Apply(Travellers group, Entity[] members, WorldTransform target, Vector3 velocity, IReadOnlyCollection<Entity>? adrift)
    {
        var root = group.Root.Data.GetWorldTransform();
        var turn = target.Orientation * Quaternion.Inverse(root.Orientation);
        var led = (Vector3)group.Velocity;
        // Read all live poses before the first teleport. Only rigidly docked members
        // retain their entrance offsets. Hinges, crew and debris keep their live pose.
        var poses = new List<Pose>(members.Length);
        foreach (var e in members)
        {
            var at = e.Data.GetWorldTransform();
            var relative = (RelativeTransform)WorldTransform.GetRelativeTransform(at, root);
            var destination = e == group.Root ? target : assembly.Destination(e, target, relative * target);
            bool dynamic = e.Data.TryGet<RigidBodyData>(out var body);
            var motion = dynamic && adrift?.Contains(e) == true
                ? new RigidBodyData(velocity + Vector3.Transform(body.LinearVelocity - led, turn), Vector3.Transform(body.AngularVelocity, turn))
                : new RigidBodyData(velocity, Vector3.Zero);
            poses.Add(new Pose(e, at, destination, dynamic ? body : null, motion));
        }
        int i = 0;
        try
        {
            for (; i < poses.Count; ++i)
            {
                var p = poses[i];
                p.Entity.Data.Teleport(p.After);
                if (p.Previous.HasValue)
                    p.Entity.Data.Set(p.Motion);
            }
        }
        catch
        {
            for (; i >= 0; --i)
            {
                var p = poses[i];
                try
                {
                    p.Entity.Data.Teleport(p.Before);
                    if (p.Previous is { } original)
                        p.Entity.Data.Set(original);
                }
                catch (Exception rollback) { SE2Core.Log.Write($"Dock rollback {p.Entity.DEntity}: {rollback.Message}"); }
            }
            throw;
        }
    }
}
