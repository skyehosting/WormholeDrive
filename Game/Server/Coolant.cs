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
/// What cools a drive: hydrogen out of the ship's tanks (those on stockpile are left alone), or ice. That it melts out of its own storage
/// (<see cref="IceStorage"/>), into which it pulls what its heat takes (<see cref="IceFill"/>) from the containers joined to it
/// (<see cref="IceStores"/>); a drive without one melts it straight out of those. Which of the two, and which in its place once that runs out, is the drive's <see cref="CoolantPlan"/>.
/// What costs nothing (<see cref="FreeOfCost"/>) is cooled without any.
/// </summary>
internal sealed class Coolant
{

    private static readonly Guid IceOre = new("6ae64849-8c10-4341-88da-dbe385cbb3bb");
    private const double LookAgain = 2; // seconds between looks at what the ship has
    private const double Fresh = 0.5;   // seconds: tonnes go over at once, and not out of a ship that has undocked since the last look

    private sealed class Found
    {
        public double At = double.NegativeInfinity;
        public List<ResourceContainerComponent> Tanks = [];
        /// <summary>The containers joined to it. Its own storage isn't among them.</summary>
        public List<InventoryComponent> Ice = [];
        public IceStorage? Own;
        /// <summary>Which look at those (<see cref="At"/>) it was last filled after.</summary>
        public double Filled = double.NegativeInfinity;
        /// <summary>Ice is taken in lots, not in crumbs: what of the last one hasn't been used up yet.</summary>
        public double Melting;
    }

    private readonly Dictionary<WormholeDriveComponent, Found> _known = new();
    private ItemDefinition? _ice;

    /// <summary>Takes so many degrees away, or as many as there is coolant for.</summary>
    /// <param name="ahead">How many there will be to take away in all, as far as can be seen: so much ice it pulls into its storage.</param>
    /// <param name="load">How much coolant each of them takes, against the rules' figure (HeatState.Load).</param>
    /// <param name="with">What did it, for the panel.</param>
    public double Take(WormholeDriveComponent drive, double degrees, double ahead, double load, CoolantPlan plan, WormholeConfig rules, double now, out string with)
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
            if (left <= 0)
                break;
            double each = load * (kind == CoolantKind.Ice ? rules.IcePerDegree : rules.HydrogenPerDegree), asked = left * each;
            double got = each <= 0 ? 0 : kind == CoolantKind.Ice ? FromIce(found, asked, ahead * each, now) : FromTanks(found, asked); // (it may cost nothing on this server)
            bool all = each <= 0 || CoolantPlan.Served(asked, got);
            if (!all && got <= 0)
                continue;
            left = all ? 0 : left - got / each;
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

    /// <summary>What there is aboard: ice in the drive's own storage and joined to it, hydrogen in the tanks. Without end where nothing is used up.</summary>
    /// <param name="within">How old the list of tanks and containers may be, in seconds.</param>
    public (double Ice, double Hydrogen) Aboard(WormholeDriveComponent drive, double now, double within)
    {
        if (FreeOfCost.For(drive.World, drive.Entity))
            return (double.PositiveInfinity, double.PositiveInfinity);
        Found found = Known(drive, now, within);
        return (Ice() is { } ice ? Holds(found, ice) : 0, found.Tanks.Where(Open).Sum(t => (double)t.CurrentChargeValue));
    }

    /// <summary>Whether it has a storage for ice of its own.</summary>
    public bool HasStorage(WormholeDriveComponent drive, double now) => Known(drive, now).Own != null;

    /// <summary>How much of the ice aboard is in the drive itself. 0 for one without a storage of its own.</summary>
    public double InStorage(WormholeDriveComponent drive, double now) => Known(drive, now) is { Own: { } own } found ? own.Holds + found.Melting : 0;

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

    /// <summary>For testing: as much ice as fits, up to so much, into the drive itself and then into what touches it.</summary>
    /// <returns>How much went into the drive (null: it has no storage) and beside it, and how many containers there are.</returns>
    public (double? Own, double Beside, int Containers) StockIce(WormholeDriveComponent drive, double wanted)
    {
        if (Ice() is not { } ice)
            return (null, 0, 0);
        double? own = IceStorage.Of(drive, ice)?.Put(wanted);
        double put = 0, rest = wanted - (own ?? 0);
        List<InventoryComponent> beside = IceStores.Beside(drive, ice);
        foreach (InventoryComponent box in beside)
            // (In smaller lots as it fills: one that doesn't fit whole may be refused whole.)
            for (double lot = rest - put; lot >= 1 && put < rest;)
            {
                double got = (double)box.AddItem(new ItemStack(ice, (FixedPoint)Math.Floor(Math.Min(lot, rest - put))));
                put += got;
                if (got < Math.Floor(lot))
                    lot /= 2;
            }
        return (own, put, beside.Count);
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

    /// <summary>For testing: no coolant left for it, neither in the tanks nor in the drive nor in what is joined to it. What others have for themselves stays.</summary>
    public void Drain(WormholeDriveComponent drive)
    {
        Found found = new();
        Look(drive, found, 0);
        foreach (ResourceContainerComponent tank in found.Tanks)
            tank.ResourceEntity.GetWritePtr<ResourceContainerComponent.ResourceContainerData>().CurrentChargeValue = 0;
        found.Own?.Empty();
        if (Ice() is { } ice)
            foreach (InventoryComponent box in found.Ice.Where(box => IceStores.Holds(box, ice) > 0))
                box.RemoveItemByDef(ice, null);
        Forget(drive);
    }

    public void Forget(WormholeDriveComponent drive) => _known.Remove(drive);

    private void Look(WormholeDriveComponent drive, Found found, double now)
    {
        found.At = now;
        found.Tanks = Stores.Aboard(drive, TankResource.Hydrogen);
        (found.Own, found.Ice) = Ice() is { } ice ? (IceStorage.Of(drive, ice), IceStores.Joined(drive, ice)) : (null, []);
    }

    private static bool Open(ResourceContainerComponent tank) => Stores.Open(tank);

    private static double FromTanks(Found found, double litres) => Stores.Take(found.Tanks, litres);

    /// <param name="wanted">How much is to be melted now.</param>
    /// <param name="ahead">How much will be in all, as far as can be seen.</param>
    private double FromIce(Found found, double wanted, double ahead, double now)
    {
        if (found.Melting < wanted && Ice() is { } ice)
        {
            double heat = ahead - found.Melting, fetch = IceFill.Next(wanted - found.Melting, heat);
            if (found.Own is { } own)
            {
                // (Once after each look: going through a whole ship for it as well isn't free.)
                if (found.Filled < found.At && now - found.At < Fresh)
                {
                    found.Filled = found.At;
                    if (IceFill.Wanted(own.Most, heat) is var belongs && IceFill.Due(own.Holds, belongs, fetch))
                        own.Fill(found.Ice, belongs);
                }
                double melts = own.Take(fetch);
                found.Melting += melts;
                fetch -= melts;
            }
            // (Straight out of the containers: a drive without a storage, and one whose own ran dry between two fillings.)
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

    private static double Holds(Found found, ItemDefinition ice) => found.Melting + (found.Own?.Holds ?? 0) + found.Ice.Sum(c => (double)IceStores.Holds(c, ice));

    private ItemDefinition? Ice() => _ice ??= Singleton<DefinitionManager>.Instance.TryGetDefinition<ItemDefinition>(IceOre, out ItemDefinition? item) ? item : null;
}
