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
/// Ships that are docked together move as one body. When they undock, the game notes it and gives each a motion of its own at the start of the
/// physics' next step. If that is the very step in which both jump to another region, their bodies are still in the old one while the game reckons
/// from where they are to be, thousands of kilometres away: the ship ends up solid metres beside where it is seen, and stays so.
/// So in that one step they still go as one, as they do when they stay docked, and are taken apart in the next, when their bodies are there.
/// </summary>
internal static class PartOnArrival
{
    private static readonly Func<SessionComponent, Session> WorldOf = AccessTools.MethodDelegate<Func<SessionComponent, Session>>(AccessTools.PropertyGetter(typeof(SessionComponent), "Session"));

    /// <summary>Steps in a row it waits at most. (One is enough for a jump.)</summary>
    private const int Patience = 5;

    /// <summary>For how many steps in a row it has waited, in each world.</summary>
    private static readonly ConditionalWeakTable<SessionComponent, StrongBox<int>> Waited = new();

    /// <summary>Whether the game is to leave it for the next step to take bodies apart.</summary>
    /// <param name="its">The part of a world's physics that joins them.</param>
    /// <param name="parted">Who has undocked from whom since the last step.</param>
    public static bool Waits(SessionComponent its, Buffer<(DEntity A, DEntity B)> parted)
    {
        StrongBox<int> steps = Waited.GetOrCreateValue(its);
        Session world = WorldOf(its);
        // (All of them, or none: somebody else's ship that is taken apart in the same step may be gone in the next.)
        bool waits = steps.Value < Patience;
        foreach ((DEntity a, DEntity b) in parted.Data)
            waits = waits && Places(world, a) is { } one && Places(world, b) is { } other && OneJump.Together(one.At, one.Next, other.At, other.Next);
        steps.Value = waits ? steps.Value + 1 : 0;
        if (waits)
            Log.Write($"Docked: {parted.Count} that undocked as they jump are taken apart in the next step, when their bodies are there ({world.Scene.DebugName}).");
        return waits;
    }

    /// <summary>Where a ship's body is and where it is to be next. Null: it is gone, or has no body.</summary>
    private static (Vector3D At, Vector3D Next)? Places(Session world, DEntity body) =>
        world.Scene.IsEntityAlive(body) && Entity.TryGetFromDataEntity(new DEntityContext(world.Scene, body)) is { } ship && ship.Data.Has<WorldTransform>()
            && DockHavok.Read(world.Get<IPhysics>(), ship, out WorldTransform there) == null ? (there.Position, ship.Data.GetWorldTransform().Position) : null;
}
