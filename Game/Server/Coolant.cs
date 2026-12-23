using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// What cools a drive: hydrogen out of the ship's tanks (those on stockpile are left alone), or ice out of any container that is
/// joined to it: one that stands against the drive, or that conveyors lead to from whatever stands against it. Which of the two,
/// and which in its place once that runs out, is the drive's <see cref="CoolantPlan"/>.
/// </summary>
internal sealed class Coolant
{
    private static readonly StringId Cargo = StringId.Get("Inventory");
    private static readonly Guid IceOre = new("6ae64849-8c10-4341-88da-dbe385cbb3bb");
    private const double LookAgain = 2; // seconds between looks at what the ship has

    private sealed class Found
    {
        public double At = double.NegativeInfinity;
        public List<ResourceContainerComponent> Tanks = [];
        public List<Entity> Containers = [];
        /// <summary>Ice comes in whole pieces: what was taken and not used up yet.</summary>
        public double Melting;
    }

    private readonly Dictionary<WormholeDriveComponent, Found> _known = new();
    private ItemDefinition? _ice;

    /// <summary>Takes so many degrees away, or as many as there is coolant for.</summary>
    /// <param name="load">How much coolant each of them takes, against the rules' figure (HeatState.Load).</param>
    /// <param name="with">What did it, for the panel.</param>
    public double Take(WormholeDriveComponent drive, double degrees, double load, CoolantPlan plan, WormholeConfig rules, double now, out string with)
    {
        Found found = Known(drive, now);
        double left = degrees;
        var used = new List<string>();
        foreach (CoolantKind kind in plan.Backup is { } backup ? new[] { plan.First, backup } : [plan.First])
        {
            if (left <= degrees * 1e-6)
                break;
            double each = load * (kind == CoolantKind.Ice ? rules.IcePerDegree : rules.HydrogenPerDegree);
            double got = each <= 0 ? left : (kind == CoolantKind.Ice ? FromIce(found, left * each) : FromTanks(found, left * each)) / each; // (it may cost nothing on this server)
            if (got <= 0)
                continue;
            left -= got;
            used.Add(CoolantPlan.Name(kind).ToLowerInvariant());
        }
        with = string.Join(" and ", used);
        return Math.Clamp(degrees - left, 0, degrees);
    }

    /// <param name="within">How old what is known may be: going through a whole ship for it isn't free.</param>
    private Found Known(WormholeDriveComponent drive, double now, double within = LookAgain)
    {
        if (!_known.TryGetValue(drive, out Found? found))
            _known[drive] = found = new Found();
        if (now - found.At > within)
            Look(drive, found, now);
        return found;
    }

    /// <summary>What there is aboard to cool a drive with: ice joined to it, hydrogen in the tanks.</summary>
    public CoolantKind? Detect(WormholeDriveComponent drive, double now)
    {
        Found found = Known(drive, now);
        return CoolantPlan.Found(Ice() is { } ice && Holds(found, ice) > 0, found.Tanks.Any(t => Open(t) && t.CurrentChargeValue > 0));
    }

    /// <summary>What there is aboard: ice joined to the drive, hydrogen in the tanks.</summary>
    /// <param name="within">How old the list of tanks and containers may be, in seconds.</param>
    public (double Ice, double Hydrogen) Aboard(WormholeDriveComponent drive, double now, double within)
    {
        Found found = Known(drive, now, within);
        return (Ice() is { } ice ? Holds(found, ice) : 0, found.Tanks.Where(Open).Sum(t => (double)t.CurrentChargeValue));
    }

    /// <summary>How many degrees what is at hand could take away in all, at the rules' figure for each.</summary>
    /// <param name="roughly">For the panel, which every drive has up to date all the time.</param>
    /// <param name="refresh">At opening time, check connections again unless already checked this tick.</param>
    public double Holds(WormholeDriveComponent drive, CoolantPlan plan, WormholeConfig rules, double now, bool roughly = false, bool refresh = false)
    {
        Found found = Known(drive, now, refresh ? 0 : roughly ? 10 : LookAgain);
        double degrees = 0;
        foreach (CoolantKind kind in Enum.GetValues<CoolantKind>())
        {
            if (!plan.Uses(kind))
                continue;
            double each = kind == CoolantKind.Ice ? rules.IcePerDegree : rules.HydrogenPerDegree;
            if (each <= 0)
                return double.PositiveInfinity; // it costs nothing on this server
            degrees += (kind == CoolantKind.Ice ? Ice() is { } ice ? Holds(found, ice) : 0 : found.Tanks.Where(Open).Sum(t => (double)t.CurrentChargeValue)) / each;
        }
        return degrees;
    }

    /// <summary>For testing: as much ice as fits, up to so much, into what touches the drive. How much went in, and into how many.</summary>
    public (double Ice, int Containers) StockIce(WormholeDriveComponent drive, double wanted)
    {
        double put = 0;
        List<Entity> beside = Beside(drive);
        if (Ice() is { } ice)
            foreach (Entity box in beside)
                // (In smaller lots as it fills: one that doesn't fit whole may be refused whole.)
                for (double lot = wanted - put; lot >= 1 && put < wanted;)
                {
                    double got = Storage(box) is { } cargo ? (double)cargo.AddItem(new ItemStack(ice, (FixedPoint)Math.Floor(Math.Min(lot, wanted - put)))) : 0;
                    put += got;
                    if (got < Math.Floor(lot))
                        lot /= 2;
                }
        return (put, beside.Count);
    }

    /// <summary>For testing: fills every hydrogen tank of the ship. How many there are, and what they hold.</summary>
    public (double Litres, int Tanks) StockHydrogen(WormholeDriveComponent drive)
    {
        Found found = new();
        Look(drive, found, 0);
        foreach (ResourceContainerComponent tank in found.Tanks)
            tank.ResourceEntity.GetWritePtr<ResourceContainerComponent.ResourceContainerData>().CurrentChargeValue = tank.MaxChargeValue;
        return (found.Tanks.Sum(t => (double)t.MaxChargeValue), found.Tanks.Count);
    }

    /// <summary>For testing: no coolant left, neither in the tanks nor beside the drive.</summary>
    public void Drain(WormholeDriveComponent drive)
    {
        Found found = new();
        Look(drive, found, 0);
        foreach (ResourceContainerComponent tank in found.Tanks)
            tank.ResourceEntity.GetWritePtr<ResourceContainerComponent.ResourceContainerData>().CurrentChargeValue = 0;
        if (Ice() is { } ice)
            foreach (Entity box in found.Containers)
                Storage(box)?.RemoveItemByDef(ice, null);
        Forget(drive);
    }

    public void Forget(WormholeDriveComponent drive) => _known.Remove(drive);

    private static void Look(WormholeDriveComponent drive, Found found, double now)
    {
        found.At = now;
        found.Tanks = [];
        foreach (Entity grid in drive.Grid.GetAllGridsInShip().Append(drive.Grid.Entity).Distinct())
        {
            if (grid.Gone() || grid.TryGet<CubeGridComponent>() is not { } ship) continue;
            // Inspect named containers too. The game's default visitor only
            // requests one component per block with an empty key.
            foreach (CubeBlockComponent? block in ship.CubeBlockStorage.GetAllCubeBlocks())
            {
                if (block?.Entity is not { } entity || entity.Gone()) continue;
                foreach (var component in entity.Components)
                    if (component is ResourceContainerComponent tank && tank.ResourceType is { } type
                        && TankResource.IsHydrogen(type.Name) && !found.Tanks.Contains(tank))
                        found.Tanks.Add(tank);
            }
        }
        found.Containers = Joined(drive);
    }

    // Use the same inventory for discovery, measuring and taking ice. Some
    // containers expose a default inventory without the vanilla alias.
    private static InventoryComponent? Storage(Entity box) =>
        box.TryGet<InventoryComponent>(Cargo) ?? box.TryGet<InventoryComponent>();

    /// <summary>The containers that touch the drive, and those that conveyors lead to from anything that does.</summary>
    private static List<Entity> Joined(WormholeDriveComponent drive)
    {
        List<Entity> touching = Touching(drive);
        var found = touching.Where(b => Storage(b) != null).ToHashSet();
        if (drive.Grid.Entity.TryGet<ConveyorSystemComponent>() is { } conveyors)
            foreach (Entity block in touching.Append(drive.Entity))
                foreach (DEntity far in conveyors.TryGetGroup(block.DEntity)?.Blocks ?? [])
                    if (Entity.TryGetFromDataEntity((Scene: drive.World.Scene, Entity: far)) is { } box && box != drive.Entity && !box.Gone() && Storage(box) != null)
                        found.Add(box);
        return found.ToList();
    }

    private static List<Entity> Beside(WormholeDriveComponent drive) => Touching(drive).Where(b => Storage(b) != null).ToList();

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

    private static bool Open(ResourceContainerComponent tank) => !tank.Entity.Gone() &&
        tank.Mode != ContainerMode.Charge && tank.ResourceEntity.Has<ResourceNode>();

    private static double FromTanks(Found found, double litres)
    {
        double got = 0;
        foreach (ResourceContainerComponent tank in found.Tanks)
        {
            if (got >= litres)
                break;
            if (!Open(tank))
                continue;
            FixedPoint take = FixedPoint.Min((FixedPoint)(litres - got), tank.CurrentChargeValue);
            if (take <= 0)
                continue;
            var resource = tank.ResourceEntity;
            if (!resource.TryGet<ResourceNode>(out var node)) continue;
            ref var data = ref resource.GetWritePtr<ResourceContainerComponent.ResourceContainerData>();
            var remaining = data.CurrentChargeValue - take;
            var demand = TankResource.RefillDemand(data.Mode, data.MaxCapacity, remaining,
                data.Definition.Value.MaxChargingRate, node.MaxResourcesIn);
            data.CurrentChargeValue = remaining;
            got += (double)take;
            if (demand > node.MaxResourcesIn)
                resource.GetWritePtr<ResourceNode>().MaxResourcesIn = demand;
        }
        return got;
    }

    private double FromIce(Found found, double wanted)
    {
        if (found.Melting < wanted && Ice() is { } ice)
        {
            double fetch = Math.Max(Math.Ceiling(wanted - found.Melting), 25); // a handful at a time, not a crumb every frame
            foreach (Entity box in found.Containers)
            {
                if (fetch <= 0 || box.Gone() || Storage(box) is not { } cargo)
                    continue;
                FixedPoint has = cargo.CountItem(ice);
                if (has <= 0)
                    continue;
                double got = (double)cargo.RemoveItemByDef(ice, FixedPoint.Min((FixedPoint)fetch, has)).Amount;
                found.Melting += got;
                fetch -= got;
            }
        }
        double used = Math.Min(wanted, found.Melting);
        found.Melting -= used;
        return used;
    }

    private static double Holds(Found found, ItemDefinition ice) => found.Melting + found.Containers.Where(c => !c.Gone()).Sum(c => Storage(c) is { } cargo ? (double)cargo.CountItem(ice) : 0);

    private ItemDefinition? Ice() => _ice ??= Singleton<DefinitionManager>.Instance.TryGetDefinition<ItemDefinition>(IceOre, out ItemDefinition? item) ? item : null;
}
