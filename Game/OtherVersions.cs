using Keen.Game2.Simulation.GameSystems.BlockPlacement.Projections;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.DCS.Serialization;
using Keen.VRage.Multiplayer.Replications.FailureStrategies;
using Keen.VRage.Multiplayer.Replications.InProcess;
using Keen.VRage.Multiplayer.Utils;
using WormholeDrive.Game.Drive;

namespace WormholeDrive.Game;

/// <summary>
/// Blocks of ours that go between games of different versions, or once did. The game brings a world's blocks up to date, but not what comes over the network:
/// a drive without its storage for ice (<see cref="StoragePart"/>), from a version before 0.14.0, ended the game of the player who placed it, and one with it
/// that a server before 0.14.0 took for a projection ended that server's world as it was welded or loaded.
/// </summary>
internal static class OtherVersions
{
    // ---- Over the network ----

    /// <summary>A block has just been read, out of what came over the network or out of a save.</summary>
    private static void Arrived(EntityObjectBuilderObjectBuilder? value) => StoragePart.Add(value?.Definition, value?.ObjectBuilders);

    /// <summary>This player's game asks the server to build something: on its own, onto a ship, onto a projection.</summary>
    private static void PlacedAlone(Session session, ref Detached<EntityBundle> detachedBundle) => Placed(session, ref detachedBundle);

    private static void PlacedOnGrid(SkipOnReplicationFail<CubeGridComponent> grid, ref Detached<EntityBundle> detachedBundle) =>
        Placed(grid.Value?.Entity.GetSession(), ref detachedBundle);

    private static void PlacedOnProjection(SkipOnReplicationFail<ProjectionSourceComponent> projection, ref Detached<EntityBundle> detachedBundle) =>
        Placed(projection.Value?.Entity.GetSession(), ref detachedBundle);

    private static void Placed(Session? session, ref Detached<EntityBundle> sent)
    {
        if (sent.Value is { } blocks)
            sent = Sent(session, blocks);
    }

    /// <summary>These blocks as the server has them that they are sent to. What the player holds in hand stays as it is.</summary>
    public static EntityBundle Sent(Session? session, EntityBundle blocks)
    {
        // (Where this game runs the world the server is of its own version, and is handed the very same blocks.)
        if (ServerRules.StoresIce || session?.TryGet<IInProcessReplicationPairingProvider>() != null || !Drives(blocks).Any(StoragePart.In))
            return blocks;
        EntityBundle older = blocks.CloneBundle();
        foreach (EntityObjectBuilder drive in Drives(older))
            StoragePart.Remove(drive.Definition, drive.ObjectBuilders);
        return older;
    }

    /// <summary>On their own or anywhere in the ships that are pasted.</summary>
    private static List<EntityObjectBuilder> Drives(EntityBundle blocks)
    {
        var all = new List<EntityObjectBuilder>();
        foreach (EntityObjectBuilder one in blocks.Builders)
            all.AddRange(one.ChildsOfTypeRecursive<object, WormholeDriveObjectBuilder>().Select(d => d.EOB));
        return all;
    }

    // ---- In saves: a world of an older server into which a newer player's game has put such a block ----

    /// <summary>Before the game works out how the blocks of a save differ from today's.</summary>
    private static void BeforeSave(EOBUpdateContext __instance)
    {
        foreach (EOBSnapshot kind in __instance.Snapshots.Values)
            kind.ObjectBuilders = StoragePart.Fitted(kind.Definition, kind.Components, kind.ObjectBuilders);
    }

    /// <summary>Before it changes one of them by that: it has to be as the save says that all of its kind are. (On several threads at once.)</summary>
    private static void BeforeBlock(EOBUpdateContext __instance, EntityObjectBuilderObjectBuilder eobob)
    {
        if (StoragePart.KeyIn(eobob.Definition) is not { } key || !__instance.Snapshots.TryGetValue(eobob.Definition.Guid, out EOBSnapshot? kind))
            return;
        if (kind.Components.Contains(key))
            StoragePart.Add(eobob.Definition, eobob.ObjectBuilders);
        else
            StoragePart.Remove(eobob.Definition, eobob.ObjectBuilders);
    }
}
