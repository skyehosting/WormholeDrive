using Keen.Game2.Simulation.GameSystems.Factions;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.WorldObjects.Items.ResourceContainers;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Definitions;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>What a ship has stored, power in its batteries or hydrogen in its tanks, and how some of it is taken out at once.</summary>
internal static class Stores
{
    /// <summary>Every tank or battery for this aboard: on the drive's grid and all that make one ship with it, but for what is a stranger's.</summary>
    public static List<ResourceContainerComponent> Aboard(WormholeDriveComponent drive, StringId resource)
    {
        CubeGridComponent grid = drive.Grid;
        var found = new HashSet<ResourceContainerComponent>();
        foreach (Entity one in grid.GetAllGridsInShip().Append(grid.Entity).Distinct())
        {
            if (one.Gone() || one.TryGet<CubeGridComponent>() is not { } ship || !MayTake(drive, one))
                continue;
            // (Those with a name of their own too: the game's visitor asks each block only for the one without.)
            foreach (CubeBlockComponent? block in ship.CubeBlockStorage.GetAllCubeBlocks())
            {
                if (block?.Entity is not { } entity || entity.Gone())
                    continue;
                foreach (var component in entity.Components)
                    if (component is ResourceContainerComponent store && store.ResourceType is { } type && TankResource.Is(type.Name, resource))
                        found.Add(store);
            }
        }
        return found.ToList();
    }

    /// <summary>Whether a drive may take of what a grid has stored. The game's own power goes from ship to ship whoever they belong to; what we take at once doesn't.</summary>
    public static bool MayTake(WormholeDriveComponent drive, Entity grid)
    {
        Entity own = drive.Grid.Entity;
        if (grid == own)
            return true;
        try
        {
            return StoreRights.MayTake(OwnerOf(own), OwnerOf(grid), default, (a, b) => drive.World.Get<IFactions>().InSameFaction(a, b));
        }
        catch (Exception ex)
        {
            if (!_failed)
                Log.Write($"Whose the ships joined to {drive.Name} are couldn't be told, so nothing is taken from them: {ex.Message}");
            _failed = true;
            return false;
        }
    }

    private static bool _failed;

    private static IdentityId OwnerOf(Entity grid) => grid.TryGet<OwnershipComponent>()?.Owner ?? default;

    /// <summary>Whether it gives anything away: not one that is switched off, or set to fill up only.</summary>
    public static bool Open(ResourceContainerComponent store) => !store.Entity.Gone() &&
        store.Mode != ContainerMode.Charge && store.ResourceEntity.Has<ResourceNode>();

    /// <summary>Takes up to so much out of them. How much it got.</summary>
    public static double Take(IEnumerable<ResourceContainerComponent> stores, double wanted)
    {
        double got = 0;
        foreach (ResourceContainerComponent store in stores)
        {
            if (got >= wanted)
                break;
            if (!Open(store))
                continue;
            FixedPoint take = FixedPoint.Min((FixedPoint)(wanted - got), store.CurrentChargeValue);
            var resource = store.ResourceEntity;
            if (take <= 0 || !resource.TryGet<ResourceNode>(out var node))
                continue;
            if (resource.Get<ResourceContainerComponent.ResourceContainerData>().Definition.Value.InfiniteSourceInCreative && FreeOfCost.For(store.Entity.GetSession(), store.Entity))
            {
                got += (double)take; // (the game takes nothing out of it either)
                continue;
            }
            EmptyCells(store, (double)take);
            ref var data = ref resource.GetWritePtr<ResourceContainerComponent.ResourceContainerData>();
            FixedPoint remaining = data.CurrentChargeValue - take;
            FixedPoint demand = TankResource.RefillDemand(data.Mode, data.MaxCapacity, remaining, data.Definition.Value.MaxChargingRate, node.MaxResourcesIn);
            data.CurrentChargeValue = remaining;
            got += (double)take;
            if (demand > node.MaxResourcesIn)
                resource.GetWritePtr<ResourceNode>().MaxResourcesIn = demand;
        }
        return got;
    }

    /// <summary>What the game wouldn't take out of a battery's cells by itself (<see cref="CellDrain"/>).</summary>
    private static void EmptyCells(ResourceContainerComponent store, double take)
    {
        if (store is not ResourceContainerInventoryComponent || store.Entity.TryGet<InventorySlotsServerComponent>() is not { } slots)
            return;
        var kinds = Singleton<DefinitionManager>.Instance.GetConfiguration<ResourceContainerItemsConfiguration>().Containers;
        var cells = new List<(ResourceContainerItemMetaData Cell, double Most)>();
        foreach (InventoryComponent slot in slots.Inventories)
            foreach (ItemStack item in slot.Items)
                if (item.MetaData is ResourceContainerItemMetaData cell && kinds.TryGetValue(item.Definition, out var kind))
                    cells.Add((cell, (double)(item.Amount * kind.MaxStored)));
        double[] holds = cells.Select(c => (double)c.Cell.FillRatio * c.Most).ToArray(), left = CellDrain.Before(holds, take);
        for (int i = 0; i < cells.Count; i++)
            if (left[i] < holds[i] && cells[i].Most > 0)
                cells[i].Cell.FillRatio = FixedPoint.Clamp((FixedPoint)(left[i] / cells[i].Most), 0, 1);
    }
}
