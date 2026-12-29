using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.PersistentRequests;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Where a drive finds its ice: in what stands against it, and in all that conveyors lead to from there, by the game's own way through
/// them: past sorters that let ice through, and on into docked ships and what rotors, pistons and hinges carry. What a drive has in
/// itself is not among it (<see cref="IceStorage"/>). What another one or a gas generator has in itself is, but is left to it (<see cref="Holds"/>).
/// </summary>
internal static class IceStores
{
    /// <summary>What touches the drive, and what conveyors lead to from anything that does. Never the drive's own storage, which they lead to as well.</summary>
    public static List<InventoryComponent> Joined(WormholeDriveComponent drive, ItemDefinition ice)
    {
        List<Entity> touching = Touching(drive);
        var found = Within(touching, ice).ToHashSet();
        if (drive.Grid.Entity.TryGet<ConveyorSystemComponent>() is not { } conveyors)
            return found.ToList();
        ConveyorGraph graph = conveyors.ConveyorGraph;
        var starts = touching.Append(drive.Entity).SelectMany(b => graph.TryGetNodeIndices(b.DEntity, out List<int> nodes) ? nodes : []).Where(n => graph.GetNode(n).IsEnabled);
        foreach (int start in PipeStarts.Of(starts, n => Beyond(graph, n), n => graph.GetNode(n).FilterDecoration.HasValue))
        {
            foreach (InventoryComponent store in ConveyorSystemComponent.IterateReachableInventories(start, conveyors, ice, followEdgeDirection: false))
                if (!store.Entity.Gone())
                    found.Add(store);
        }
        // (Most of them stand on a few grids: whose those are is asked once for each.)
        var ours = new Dictionary<Entity, bool>();
        found.RemoveWhere(store =>
        {
            if (store.Entity == drive.Entity)
                return true;
            if (store.Entity.TryGet<CubeBlockComponent>()?.Grid.Entity is not { } grid)
                return true;
            if (!ours.TryGetValue(grid, out bool may))
                ours[grid] = may = Stores.MayTake(drive, grid);
            return !may;
        });
        return found.ToList();
    }

    /// <summary>What ice fits into right against the drive, and may be taken out of again.</summary>
    public static List<InventoryComponent> Beside(WormholeDriveComponent drive, ItemDefinition ice) => Within(Touching(drive), ice).Where(s => !Keeps(s, ice)).ToList();

    /// <summary>How much of it may be taken: none from a block that has it for itself, such as a gas generator or another drive.</summary>
    public static FixedPoint Holds(InventoryComponent store, ItemDefinition ice)
    {
        FixedPoint has = store.Entity.Gone() ? 0 : store.CountItem(ice);
        return has <= 0 || Keeps(store, ice) ? 0 : has;
    }

    private static bool Keeps(InventoryComponent store, ItemDefinition ice) => store.Entity.Components.OfType<IItemRequestModifier>().Any(m => !m.CanPullFrom(store, ice));

    private static IEnumerable<InventoryComponent> Within(IEnumerable<Entity> blocks, ItemDefinition ice) =>
        blocks.SelectMany(b => b.Components.OfType<InventoryComponent>()).Where(ice.CanFitInventoryFilter);

    private static IEnumerable<int> Beyond(ConveyorGraph graph, int node)
    {
        foreach ((int next, ConveyorNode.EdgeInfo edge) in graph.GetNode(node).Edges)
            if (edge.IsEnabledMultiplicity > 0 && graph.GetNode(next).IsEnabled)
                yield return next;
    }

    /// <summary>Every block that touches the drive, whichever of its walls does.</summary>
    private static List<Entity> Touching(WormholeDriveComponent drive)
    {
        var beside = new HashSet<Entity>();
        BoundingBoxI box = drive.Block.AABB;
        CubeGridComponent grid = drive.Grid;
        void At(int x, int y, int z)
        {
            if (grid.GetBlock(new Vector3I(x, y, z)) is { } block && block != drive.Entity)
                beside.Add(block);
        }
        for (int x = box.Min.X; x <= box.Max.X; x++)
            for (int y = box.Min.Y; y <= box.Max.Y; y++)
            {
                At(x, y, box.Min.Z - 1);
                At(x, y, box.Max.Z + 1);
            }
        for (int x = box.Min.X; x <= box.Max.X; x++)
            for (int z = box.Min.Z; z <= box.Max.Z; z++)
            {
                At(x, box.Min.Y - 1, z);
                At(x, box.Max.Y + 1, z);
            }
        for (int y = box.Min.Y; y <= box.Max.Y; y++)
            for (int z = box.Min.Z; z <= box.Max.Z; z++)
            {
                At(box.Min.X - 1, y, z);
                At(box.Max.X + 1, y, z);
            }
        return beside.ToList();
    }
}
