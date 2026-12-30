using System.Reflection;
using HarmonyLib;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Game.Multiplayer;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Data;

namespace WormholeDrive.Game.Client;

/// <summary>
/// On a player's side the game steers most things that the server moves by giving them the speed that brings them to their next place.
/// What is far from it, it puts there instead, but leaves it the speed it had, so it flies on one step past its place: at 60 m/s, a
/// metre for one picture, of the ship one sits in too. So whatever jumps is put there at rest, in that one step. (In the steps after it
/// the server still says that it has jumped, but there it is steered again: whoever stands aboard needs the deck to have its speed.)
/// </summary>
internal static class JumpPlacing
{
    /// <summary>Metres between a body and its next place. (The fastest ship makes some 5 m in a step.)</summary>
    private const double Jump = 100;

    /// <summary>The game's own ways to read and to set where a body is, which can't be seen from outside.</summary>
    private sealed record Bodies(Func<DEntityContext, WorldTransform?> Place, Action<DEntityContext, WorldTransform> Rest);

    private unsafe delegate void Put<TWorld>(TWorld* world, DEntity body, in WorldTransform place, in RigidBodyData speed) where TWorld : unmanaged;
    private unsafe delegate void Get<TWorld>(TWorld* world, DEntity body, ref WorldTransform place, ref RigidBodyData speed) where TWorld : unmanaged;

    internal static readonly Func<SessionComponent, Session> WorldOf = AccessTools.MethodDelegate<Func<SessionComponent, Session>>(AccessTools.PropertyGetter(typeof(SessionComponent), "Session"));
    private static readonly Lazy<Bodies> Game = new(Bind);

    /// <summary>Whether this build of the game has all that is needed. Says what is missing by its error.</summary>
    public static bool Possible => Game.Value != null;

    /// <summary>Whether something is about to jump, asked right before the game steers or puts it to its next place.</summary>
    public static bool Jumps(SessionComponent physics, DEntity body, in WorldTransform next)
    {
        var it = new DEntityContext(WorldOf(physics).Scene, body);
        return it.TryGet<MotionHistory>(out var told) && (told.Newest.Flags & MotionStateFlags.Teleported) != 0
            && Game.Value.Place(it) is { } at && Vector3D.DistanceSquared(at.Position, next.Position) > Jump * Jump;
    }

    /// <summary>Right after the game has put something there that has jumped.</summary>
    public static void Rest(SessionComponent physics, DEntity body, in WorldTransform place) => Game.Value.Rest(new DEntityContext(WorldOf(physics).Scene, body), place);

    private static Bodies Bind()
    {
        Type Havok(string name) => typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok." + name, true)!;
        return (Bodies)typeof(JumpPlacing).GetMethod(nameof(Create), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(Havok("BodyProxy"), Havok("Core.HknpWorld")).Invoke(null, null)!;
    }

    private static unsafe Bodies Create<TProxy, TWorld>() where TProxy : unmanaged where TWorld : unmanaged
    {
        FieldInfo world = typeof(TProxy).GetField("World") ?? throw new MissingFieldException("BodyProxy.World");
        Type body = typeof(DEntity), place = typeof(WorldTransform).MakeByRefType(), speed = typeof(RigidBodyData).MakeByRefType(), its = typeof(TWorld).MakePointerType();
        var put = typeof(TWorld).GetMethod("SetBodyInfo", [its, body, place, speed])?.CreateDelegate<Put<TWorld>>() ?? throw new MissingMethodException("HknpWorld.SetBodyInfo");
        var get = typeof(TWorld).GetMethod("GetBodyInfo", [its, body, place, speed])?.CreateDelegate<Get<TWorld>>() ?? throw new MissingMethodException("HknpWorld.GetBodyInfo");
        return new Bodies(it =>
        {
            if (World(it) is var where && where == null)
                return null;
            WorldTransform at = default;
            RigidBodyData goes = default;
            get(where, it.Entity, ref at, ref goes);
            return at;
        }, (it, to) =>
        {
            if (World(it) is var where && where != null)
                put(where, it.Entity, in to, default);
        });

        TWorld* World(DEntityContext it) => it.TryGet<TProxy>(out var proxy) ? (TWorld*)Pointer.Unbox(world.GetValue(proxy)!) : null;
    }
}
