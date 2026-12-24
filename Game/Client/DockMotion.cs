using System.Reflection;
using Keen.VRage.Core;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Physics;

namespace WormholeDrive.Game.Client;

// Client only. A world-space SetBodyInfo can translate the entire shared
// group. Use Havok's body-to-motion offset setter with an aligned HkQTransform
// as in MotionSharedBodyPartProvider.UpdatePartTransform.
internal static class DockMotion
{
    private unsafe delegate TBody* GetBody<TWorld, TId, TBody>(ref TWorld world, TId id) where TBody : unmanaged;
    private delegate RelativeTransform GetLocal<TBody>(ref TBody body);
    private delegate void Pack<TQ>(ref TQ pose, RelativeTransform local);
    private unsafe delegate void SetLocal<TWorld, TId, TQ, TMode>(TWorld* world, TId body, TQ* offset, TMode activation)
        where TWorld : unmanaged where TQ : unmanaged;
    private unsafe delegate TMotion GetMotion<TWorld, TId, TMotion>(TWorld* world, TId id)
        where TWorld : unmanaged;
    private delegate bool Check<TWorld, TId>(ref TWorld world, TId id);
    private delegate bool ApplyPose(IPhysics physics, Entity[] grids,
        WorldTransform[] before, WorldTransform[] goals, bool sectionsOnly);
    private static readonly Lazy<ApplyPose> Writer = new(Bind);

    internal static void Apply(IPhysics physics, Entity[] members, WorldTransform[] before, WorldTransform[] goals)
    {
        if (members.Length != before.Length || members.Distinct().Count() != members.Length)
            throw new InvalidOperationException("Incomplete or duplicate client bodies");
        Writer.Value(physics, members, before, goals, false);
    }

    internal static bool Refresh(IPhysics physics, Entity[] members, WorldTransform[] before) =>
        Writer.Value(physics, members, before, before, true);

    private static ApplyPose Bind()
    {
        Type Havok(string name) => typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok." + name, true)!;
        var factory = typeof(DockMotion).GetMethod(nameof(Create), BindingFlags.NonPublic | BindingFlags.Static)!;
        return (ApplyPose)factory.MakeGenericMethod(
            Havok("BodyProxy"), Havok("Core.HknpWorld"), Havok("Core.HknpBodyId"), Havok("Core.HknpMotionId"),
            Havok("Core.HknpBody"), Havok("Core.HkQTransform"), Havok("Core.HknpWorldWriter+ActivationMode"))
            .Invoke(null, [Havok("HavokSessionComponent"), Havok("HkWorld")])!;
    }

    private static unsafe ApplyPose Create<TProxy, TWorld, TId, TMotion, TBody, TQ, TMode>(
        Type session, Type hkWorld)
        where TProxy : unmanaged where TWorld : unmanaged where TId : unmanaged where TMotion : unmanaged
        where TBody : unmanaged where TQ : unmanaged where TMode : unmanaged, Enum
    {
        Type ptr = typeof(TWorld).MakePointerType();
        var world = typeof(TProxy).GetField("World")!;
        if (world.FieldType != ptr) throw new MissingFieldException("BodyProxy.World");
        var idOf = typeof(TId).GetMethod("op_Implicit", [typeof(DEntity)])!.CreateDelegate<Func<DEntity, TId>>();
        var shared = session.GetMethod("AreBodiesSharingMotion", [typeof(DEntity), typeof(DEntity)])!;
        var getMotion = hkWorld.GetMethod("GetBodyMotionId", [ptr, typeof(TId)])!
            .CreateDelegate<GetMotion<TWorld, TId, TMotion>>();
        var invalid = (TMotion)typeof(TMotion).GetField("Invalid")!.GetValue(null)!;
        var bodyOf = typeof(TWorld).GetMethod("getBody", [typeof(TId)])!.CreateDelegate<GetBody<TWorld, TId, TBody>>();
        var localOf = typeof(TBody).GetMethod("GetMotionToWorldTransform", Type.EmptyTypes)!.CreateDelegate<GetLocal<TBody>>();
        var pack = typeof(TQ).GetMethod("Set", [typeof(RelativeTransform)])!.CreateDelegate<Pack<TQ>>();
        var activate = Enum.Parse<TMode>("ACTIVATE");
        var setLocal = hkWorld.GetMethod("SetBodyToMotionTransform",
            [ptr, typeof(TId), typeof(TQ).MakePointerType(), typeof(TMode)])!.CreateDelegate<SetLocal<TWorld, TId, TQ, TMode>>();

        var valid = typeof(TWorld).GetMethod("isBodyValid", [typeof(TId)])!.CreateDelegate<Check<TWorld, TId>>();
        var added = typeof(TWorld).GetMethod("isBodyAdded", [typeof(TId)])!.CreateDelegate<Check<TWorld, TId>>();
        return (physics, bodies, before, goals, sectionsOnly) =>
        {
            var share = shared.CreateDelegate<Func<DEntity, DEntity, bool>>(physics);
            TWorld* World(Entity body)
            {
                if (!body.Data.TryGet<TProxy>(out var proxy))
                    throw new InvalidOperationException("Missing body proxy");
                var current = (TWorld*)Pointer.Unbox(world.GetValue(proxy)!);
                if (current == null) throw new InvalidOperationException("Missing Havok world");
                return current;
            }

            // The client can move bodies between clusters during streaming.
            // Check both the managed group and the native world/motion identity.
            WorldTransform Read(int i)
            {
                var body = bodies[i];
                if (DockHavok.Read(physics, body, out var pose) is { } error)
                    throw new InvalidOperationException($"Havok grid {i}: {error}");
                var current = World(body);
                if (current != World(bodies[0]) || !share(bodies[0].DEntity, body.DEntity))
                    throw new InvalidOperationException($"No common Havok group at grid {i}");
                var motion = getMotion(current, idOf(body.DEntity));
                if (motion.Equals(default(TMotion)) || motion.Equals(invalid) ||
                    !motion.Equals(getMotion(current, idOf(bodies[0].DEntity))))
                    throw new InvalidOperationException($"Static, invalid or different Havok motion at grid {i}");
                return pose;
            }

            RelativeTransform Offset(int i)
            {
                Read(i);
                var body = bodyOf(ref *World(bodies[i]), idOf(bodies[i].DEntity));
                if (body == null) throw new InvalidOperationException($"Havok missing body at grid {i}");
                return localOf(ref *body);
            }

            var original = new RelativeTransform[bodies.Length];
            for (int i = 0; i < bodies.Length; ++i) original[i] = Offset(i);
            var offsets = DockPlacement.MotionOffsets(before, goals, original);

            void Set(int i, TId id, RelativeTransform offset)
            {
                byte* buffer = stackalloc byte[sizeof(TQ) + 15];
                TQ* packed = (TQ*)(((nuint)buffer + 15) & ~(nuint)15);
                *packed = default;
                pack(ref *packed, offset);
                setLocal(World(bodies[i]), id, packed, activate);
            }

            TId MainId(int i) => idOf(bodies[i].DEntity);
            if (sectionsOnly)
            {
                var origin = (nint)World(bodies[0]);
                var motion = getMotion((TWorld*)origin, MainId(0));
                RelativeTransform Section(int i, TId id)
                {
                    var current = World(bodies[i]);
                    if ((nint)current != origin || !valid(ref *current, id) || !added(ref *current, id) ||
                        !getMotion(current, id).Equals(motion) || !getMotion(current, MainId(i)).Equals(motion))
                        throw new InvalidOperationException("Inactive section or shared motion changed");
                    var part = bodyOf(ref *current, id);
                    if (part == null) throw new InvalidOperationException("Missing grid section");
                    return localOf(ref *part);
                }
                void MoveSection(int i, TId id, RelativeTransform target)
                {
                    Section(i, id);
                    Set(i, id, target);
                    var actual = Section(i, id);
                    if ((target.Position - actual.Position).Length() > .005 ||
                        !WormholeDrive.Rules.Docking.Aligned(0, target.Orientation, actual.Orientation))
                        throw new InvalidOperationException("Grid section readback mismatch");
                }
                return DockSections.Refresh<TProxy, TId>(physics, bodies, original, Section, MoveSection, MainId);
            }

            void Write(int i, WorldTransform target)
            {
                Read(i);
                var offset = target.Equals(before[i]) ? original[i] : offsets[i];
                Set(i, MainId(i), offset);
                var actual = Offset(i);
                var delta = (actual.Position - offset.Position).Length();
                if (!WormholeDrive.Rules.Docking.Aligned(delta, actual.Orientation, offset.Orientation))
                    throw new InvalidOperationException($"Local offset mismatch at grid {i}, delta={delta:F4}m");
            }

            DockPlacement.Commit(before, goals, Read, Write);
            return true;
        };
    }
}
