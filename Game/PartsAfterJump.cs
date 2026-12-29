using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Physics;
using WormholeDrive.Game.Client;

namespace WormholeDrive.Game;

/// <summary>
/// The game weighs a ship anew each time it has become a hundredth lighter or heavier: by fuel, ice, a block. When that falls into the very
/// step in which the ship jumps the 10,000 km to its lane, or back, all parts it is solid in (<see cref="SectionPlaces"/>) end up 25 to
/// 75 cm beside it, on the server as well, and stay there. So the game is asked to go through the parts of whatever has jumped, in its next
/// step and by its own way to ask for that, and SectionPlaces, which comes right after, finds them.
/// </summary>
internal static class PartsAfterJump
{
    /// <summary>What has jumped in each player's world since its last step ended.</summary>
    private static readonly ConditionalWeakTable<Session, ConcurrentQueue<DEntity>> Jumped = new();
    private static readonly Lazy<Action<DEntityContext>> Request = new(Bind);

    /// <summary>Whether this build of the game has all that is needed. Says what is missing by its error.</summary>
    public static bool Possible => Request.Value != null;

    /// <summary>A ship has jumped. At any time between two steps.</summary>
    public static void Look(DEntityContext ship) => Request.Value(ship);

    /// <summary>Something has jumped on a player's side. This is told in the middle of a step, when nothing can be asked for yet.</summary>
    public static void Note(SessionComponent physics, DEntity body) => Jumped.GetOrCreateValue(JumpPlacing.WorldOf(physics)).Enqueue(body);

    /// <summary>After each step of a player's world.</summary>
    public static void Tick(Session client)
    {
        if (!Jumped.TryGetValue(client, out ConcurrentQueue<DEntity>? all))
            return;
        while (all.TryDequeue(out DEntity body))
            if (client.Scene.IsEntityAlive(body)) // (it may have been taken away in the same step)
                Look(new DEntityContext(client.Scene, body));
    }

    private static Action<DEntityContext> Bind() => (Action<DEntityContext>)typeof(PartsAfterJump).GetMethod(nameof(Create), BindingFlags.NonPublic | BindingFlags.Static)!
        .MakeGenericMethod(typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok.BodyProxy", true)!).Invoke(null, null)!;

    private static Action<DEntityContext> Create<TProxy>() where TProxy : unmanaged
    {
        FieldInfo parted = typeof(TProxy).GetField("MultiPartState") ?? throw new MissingFieldException(typeof(TProxy).Name, "MultiPartState");
        MethodInfo state = Its(parted.FieldType, "GetValueOrDefault", Type.EmptyTypes);
        MethodInfo provider = Its(state.ReturnType, "GetPartProvider");
        MethodInfo ask = Its(provider.ReturnType, "RequestUpdate");
        object solid = Enum.Parse(provider.GetParameters()[0].ParameterType, "LargeCollider");
        return ship =>
        {
            // (Without parts there is nothing to look at: a small ship is one body, a person has no such thing.)
            if (ship.TryGet<TProxy>(out TProxy proxy) && state.Invoke(parted.GetValue(proxy), null) is { } whole && provider.Invoke(whole, [solid]) is { } parts)
                ask.Invoke(parts, null);
        };
    }

    private static MethodInfo Its(Type type, string name, Type[]? takes = null)
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        return (takes == null ? type.GetMethod(name, All) : type.GetMethod(name, All, takes)) ?? throw new MissingMethodException(type.Name, name);
    }
}
