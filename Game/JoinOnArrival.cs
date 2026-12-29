using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using SE2Core;
using WormholeDrive.Game.Client;
using WormholeDrive.Rules;

namespace WormholeDrive.Game;

/// <summary>
/// The physics splits space into regions. Ships that are docked together and jump into another one get a new common motion there. The game leaves
/// open whether it makes that in the step of the jump or in the next: that hangs on which other jobs a world has. On the server it is the next step,
/// when their bodies have arrived. On a player's side it is the same step: their bodies are in the new region then, but still thousands of kilometres
/// from its middle, and what is lost in rounding stays: the docked ship is drawn metres off for the whole ride.
/// So as long as the bodies are not there yet, the game's own work waits for the next step, as it does on the server.
/// Not so in a step in which one of them is taken apart from the others. It is on the game's list too, to get a motion of its own back. Until it has
/// that, it still hangs on the common one, and the game no longer knows: it would take one of the two to the new region without the other, and that
/// ends the whole program. (<see cref="PartOnArrival"/> sees to it that this isn't in the step of a jump, wherever it can.)
/// </summary>
internal static class JoinOnArrival
{
    private static readonly Func<SessionComponent, Session> WorldOf = AccessTools.MethodDelegate<Func<SessionComponent, Session>>(AccessTools.PropertyGetter(typeof(SessionComponent), "Session"));

    /// <summary>Steps in a row it waits at most. (One is enough for a jump; two if the pair is shown half way in between.)</summary>
    private const int Patience = 5;

    /// <summary>For how many steps in a row it has waited, in each world.</summary>
    private static readonly ConditionalWeakTable<SessionComponent, StrongBox<int>> Waited = new();

    private static readonly Lazy<Func<DEntityContext, bool>> Shares = new(() => (Func<DEntityContext, bool>)typeof(JoinOnArrival).GetMethod(nameof(Create), BindingFlags.NonPublic | BindingFlags.Static)!
        .MakeGenericMethod(typeof(IPhysics).Assembly.GetType("Keen.VRage.Physics.Havok.MotionSharing.SharedMotionData", true)!).Invoke(null, null)!);

    /// <summary>Whether this build of the game says who is joined to others. Says what is missing by its error.</summary>
    public static bool Possible => Shares.Value != null;

    private static Func<DEntityContext, bool> Create<TShared>() where TShared : unmanaged => body => body.Has<TShared>();

    /// <summary>Whether the game is to leave the joining of bodies for the next step.</summary>
    /// <param name="its">The part of a world's physics that joins them.</param>
    /// <param name="joining">The bodies that are to get another motion now: that of those they are joined to, or one of their own again.</param>
    public static bool Waits(SessionComponent its, in Set<DEntity> joining)
    {
        if (joining.Count == 0)
            return false;
        StrongBox<int> steps = Waited.GetOrCreateValue(its);
        Session world = WorldOf(its);
        foreach (DEntity body in joining)
            if (!Shares.Value(new DEntityContext(world.Scene, body)))
            {
                steps.Value = 0;
                return false;
            }
        foreach (DEntity body in joining)
        {
            if (Entity.TryGetFromDataEntity(new DEntityContext(world.Scene, body)) is not { } ship || !ship.Data.Has<WorldTransform>() ||
                DockHavok.Read(world.Get<IPhysics>(), ship, out WorldTransform there) != null)
                continue;
            Vector3D next = ship.Data.GetWorldTransform().Position;
            if (!OneJump.Jumps(there.Position, next))
                continue;
            bool waits = steps.Value < Patience;
            steps.Value = waits ? steps.Value + 1 : 0;
            Log.Write($"Docked: {joining.Count} that jump {Vector3D.Distance(there.Position, next) / 1000:0} km are joined again {(waits ? "in the next step, when their bodies are there" : "although their bodies are not there")} ({world.Scene.DebugName}).");
            return waits;
        }
        steps.Value = 0;
        return false;
    }
}
