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

namespace WormholeDrive.Game;

/// <summary>
/// Ships that are docked or hinged together move as one body, with one centre of mass. When the weight of one of them changes (ice is
/// melted, a tank fills), the game works that centre out anew at the start of a step: from where the ships are to be next, for bodies
/// that are still where they were. Within a flight that is a metre or two. In the step of a wormhole's jump it is hundreds of
/// kilometres, and what is lost in rounding stays: the docked ship sits metres off for the whole ride, and everybody swings about a far point.
/// So in that step they are weighed where their bodies are; the game then moves all of them at once, as it does without a change of weight.
/// </summary>
internal static class GroupWeight
{
    /// <summary>Metres between a body and where its ship is to be next. (The fastest ship makes some 5 m in a step.)</summary>
    private const double Jump = 100;

    private static readonly Func<SessionComponent, Session> WorldOf = AccessTools.MethodDelegate<Func<SessionComponent, Session>>(AccessTools.PropertyGetter(typeof(SessionComponent), "Session"));

    /// <summary>Right after the game has worked out the weight of ships that move as one.</summary>
    /// <param name="its">The part of a world's physics that joins them.</param>
    /// <param name="bodies">Who they are.</param>
    /// <param name="place">The place the centre is reckoned from: that of the first of them.</param>
    public static void Weighed(SessionComponent its, in Set<DEntity> bodies, ref WorldTransform place)
    {
        Session world = WorldOf(its);
        DEntity? first = null;
        foreach (DEntity body in bodies)
            if (first == null || body.CompareTo(first.Value) < 0)
                first = body;
        if (first == null || Entity.TryGetFromDataEntity(new DEntityContext(world.Scene, first.Value)) is not { } ship)
            return;
        if (DockHavok.Read(world.Get<IPhysics>(), ship, out WorldTransform real) != null || Vector3D.Distance(real.Position, place.Position) is not (> Jump and var far))
            return;
        place = real;
        Log.Write($"Docked: {bodies.Count} that move as one are weighed as they jump {far / 1000:0} km, where their bodies are.");
    }
}
