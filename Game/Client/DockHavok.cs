using System.Reflection;
using Keen.VRage.Core;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Physics;

namespace WormholeDrive.Game.Client;

// Only called at verified client DCS boundaries, never from a draw hook.
// These internal types are bound once. No native address survives the read.
internal static class DockHavok
{
    private delegate bool Check<TWorld, TId>(ref TWorld world, TId id);
    private delegate void Copy<TProxy>(DEntity id, TProxy proxy, ref WorldTransform pose);
    private unsafe delegate bool LayerQuery<TWorld, TId>(TWorld* world, TId id, out int layer) where TWorld : unmanaged;
    private static readonly Lazy<Func<Entity, int?>> LayerReader = new(BindLayer);
    private static readonly Lazy<Func<Entity, (string? Error, WorldTransform Pose)>> ReadBody = new(Bind);

    internal static string? Read(IPhysics physics, Entity entity, out WorldTransform pose)
    {
        pose = default;
        try
        {
            if (!physics.HasBody(entity.DEntity)) return "no-body";
            var sample = ReadBody.Value(entity);
            pose = sample.Pose;
            return sample.Error;
        }
        catch (Exception ex) { return "unavailable-" + ex.GetBaseException().GetType().Name; }
    }

    private static Func<Entity, (string?, WorldTransform)> Bind()
    {
        Type Havok(string name) => typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok." + name, true)!;
        var factory = typeof(DockHavok).GetMethod(nameof(Create), BindingFlags.NonPublic | BindingFlags.Static)!;
        return (Func<Entity, (string?, WorldTransform)>)factory.MakeGenericMethod(Havok("BodyProxy"), Havok("Core.HknpWorld"), Havok("Core.HknpBodyId"))
            .Invoke(null, [Havok("HavokSessionComponent")])!;
    }

    // Invoke only immediately after a successful Read in the same DCS slot.
    // The ECS layer and the collision filter stored on a Havok body can differ.
    internal static int? NativeLayer(Entity entity)
    {
        try { return LayerReader.Value(entity); }
        catch { return null; }
    }

    private static Func<Entity, int?> BindLayer()
    {
        Type Havok(string name) => typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok." + name, true)!;
        var factory = typeof(DockHavok).GetMethod(nameof(CreateLayer), BindingFlags.NonPublic | BindingFlags.Static)!;
        return (Func<Entity, int?>)factory.MakeGenericMethod(Havok("BodyProxy"), Havok("Core.HknpWorld"), Havok("Core.HknpBodyId"))
            .Invoke(null, [Havok("HkWorld")])!;
    }

    private static unsafe Func<Entity, int?> CreateLayer<TProxy, TWorld, TId>(Type hkWorld)
        where TProxy : unmanaged where TWorld : unmanaged where TId : unmanaged
    {
        var world = typeof(TProxy).GetField("World")!;
        if (world.FieldType != typeof(TWorld).MakePointerType()) throw new MissingFieldException("BodyProxy.World");
        var idOf = typeof(TId).GetMethod("op_Implicit", [typeof(DEntity)])!.CreateDelegate<Func<DEntity, TId>>();
        var get = hkWorld.GetMethod("TryGetBodyEntityLayerIndex", [world.FieldType, typeof(TId), typeof(int).MakeByRefType()])!
            .CreateDelegate<LayerQuery<TWorld, TId>>();
        return body =>
        {
            if (!body.Data.TryGet<TProxy>(out var proxy)) return null;
            var current = (TWorld*)Pointer.Unbox(world.GetValue(proxy)!);
            return current != null && get(current, idOf(body.DEntity), out int layer) ? layer : null;
        };
    }

    private static unsafe Func<Entity, (string?, WorldTransform)> Create<TProxy, TWorld, TId>(Type session)
        where TProxy : unmanaged where TWorld : unmanaged where TId : unmanaged
    {
        var world = typeof(TProxy).GetField("World")!;
        if (world.FieldType != typeof(TWorld).MakePointerType())
            throw new MissingFieldException("BodyProxy.World");
        var idOf = typeof(TId).GetMethod("op_Implicit", [typeof(DEntity)])!.CreateDelegate<Func<DEntity, TId>>();
        var valid = typeof(TWorld).GetMethod("isBodyValid", [typeof(TId)])!.CreateDelegate<Check<TWorld, TId>>();
        var added = typeof(TWorld).GetMethod("isBodyAdded", [typeof(TId)])!.CreateDelegate<Check<TWorld, TId>>();
        // This engine helper reads getBodyTransform, converts the cluster origin
        // to double precision and writes only the supplied local WorldTransform.
        var copy = session.GetMethod("UpdateDataFromTransformDrivenBodies", BindingFlags.NonPublic | BindingFlags.Static,
            null, [typeof(DEntity), typeof(TProxy), typeof(WorldTransform).MakeByRefType()], null)!.CreateDelegate<Copy<TProxy>>();
        return entity =>
        {
            if (!entity.Data.TryGet<TProxy>(out var proxy)) return ("no-proxy", default);
            var current = (TWorld*)Pointer.Unbox(world.GetValue(proxy)!);
            if (current == null) return ("no-world", default);
            var id = idOf(entity.DEntity);
            if (!valid(ref *current, id) || !added(ref *current, id)) return ("inactive-body", default);
            WorldTransform pose = default;
            copy(entity.DEntity, proxy, ref pose);
            return (null, pose);
        };
    }
}
