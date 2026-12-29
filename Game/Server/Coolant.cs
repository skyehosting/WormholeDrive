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
/// joined to it (<see cref="IceStores"/>). Which of the two, and which in its place once that runs out, is the drive's
/// <see cref="CoolantPlan"/>. What costs nothing (<see cref="FreeOfCost"/>) is cooled without any.
/// </summary>
internal sealed class Coolant
{

    private static readonly Guid IceOre = new("6ae64849-8c10-4341-88da-dbe385cbb3bb");
    private const double LookAgain = 2; // seconds between looks at what the ship has

    private sealed class Found
    {
        public double At = double.NegativeInfinity;
        public List<ResourceContainerComponent> Tanks = [];
        public List<InventoryComponent> Ice = [];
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
        if (FreeOfCost.For(drive.World, drive.Entity))
        {
            with = "";
            return degrees;
        }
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

    /// <summary>What there is aboard: ice joined to the drive, hydrogen in the tanks. Without end where nothing is used up.</summary>
    /// <param name="within">How old the list of tanks and containers may be, in seconds.</param>
    public (double Ice, double Hydrogen) Aboard(WormholeDriveComponent drive, double now, double within)
    {
        if (FreeOfCost.For(drive.World, drive.Entity))
            return (double.PositiveInfinity, double.PositiveInfinity);
        Found found = Known(drive, now, within);
        return (Ice() is { } ice ? Holds(found, ice) : 0, found.Tanks.Where(Open).Sum(t => (double)t.CurrentChargeValue));
    }

    /// <summary>How many degrees what is at hand could take away in all, at the rules' figure for each.</summary>
    /// <param name="roughly">For the panel, which every drive has up to date all the time.</param>
    /// <param name="refresh">At opening time, check connections again unless already checked this tick.</param>
    public double Holds(WormholeDriveComponent drive, CoolantPlan plan, WormholeConfig rules, double now, bool roughly = false, bool refresh = false)
    {
        if (FreeOfCost.For(drive.World, drive.Entity))
            return double.PositiveInfinity;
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
        if (Ice() is not { } ice)
            return (0, 0);
        List<InventoryComponent> beside = IceStores.Beside(drive, ice);
        foreach (InventoryComponent box in beside)
            // (In smaller lots as it fills: one that doesn't fit whole may be refused whole.)
            for (double lot = wanted - put; lot >= 1 && put < wanted;)
            {
                double got = (double)box.AddItem(new ItemStack(ice, (FixedPoint)Math.Floor(Math.Min(lot, wanted - put))));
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
            foreach (InventoryComponent box in found.Ice)
                box.RemoveItemByDef(ice, null);
        Forget(drive);
    }

    public void Forget(WormholeDriveComponent drive) => _known.Remove(drive);

    private void Look(WormholeDriveComponent drive, Found found, double now)
    {
        found.At = now;
        found.Tanks = Stores.Aboard(drive, TankResource.Hydrogen);
        found.Ice = Ice() is { } ice ? IceStores.Joined(drive, ice) : [];
    }

    private static bool Open(ResourceContainerComponent tank) => Stores.Open(tank);

    private static double FromTanks(Found found, double litres) => Stores.Take(found.Tanks, litres);

    private double FromIce(Found found, double wanted)
    {
        if (found.Melting < wanted && Ice() is { } ice)
        {
            double fetch = Math.Max(Math.Ceiling(wanted - found.Melting), 25); // a handful at a time, not a crumb every frame
            foreach (InventoryComponent box in found.Ice)
            {
                if (fetch <= 0)
                    break;
                FixedPoint has = IceStores.Holds(box, ice);
                if (has <= 0)
                    continue;
                double got = (double)box.RemoveItemByDef(ice, FixedPoint.Min((FixedPoint)fetch, has)).Amount;
                found.Melting += got;
                fetch -= got;
            }
        }
        double used = Math.Min(wanted, found.Melting);
        found.Melting -= used;
        return used;
    }

    private static double Holds(Found found, ItemDefinition ice) => found.Melting + found.Ice.Sum(c => (double)IceStores.Holds(c, ice));

    private ItemDefinition? Ice() => _ice ??= Singleton<DefinitionManager>.Instance.TryGetDefinition<ItemDefinition>(IceOre, out ItemDefinition? item) ? item : null;
}
