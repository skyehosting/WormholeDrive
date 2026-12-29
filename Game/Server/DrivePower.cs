using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// A drive's energy: its own charge first, then, if the server allows, the batteries of the grids it is on. One that costs nothing
/// (<see cref="FreeOfCost"/>) is always full, and stays so: that is what it goes on with once the world is switched to survival.
/// </summary>
internal sealed class DrivePower(WormholeDriveComponent drive, WormholeConfig config)
{
    private readonly bool _free = FreeOfCost.For(drive.World, drive.Entity);

    /// <summary>Whether what it does costs nothing.</summary>
    public bool Free => _free;

    /// <summary>The most it holds.</summary>
    public double StoreKwh => new PowerPrice(config) is var price && GateLinks.OnStation(drive) ? price.GateStore(drive.NeededKwh) : price.Store();
    public double CapacityKj => StoreKwh * PowerPrice.KilojoulesPerKwh;
    public double OwnKwh => drive.StoredKj / PowerPrice.KilojoulesPerKwh;
    public double BatteryKwh => config.DrainBatteries ? Batteries().Sum(b => (double)b.CurrentChargeValue) / PowerPrice.KilojoulesPerKwh : 0;
    public double AvailableKwh => _free ? double.PositiveInfinity : OwnKwh + BatteryKwh;

    /// <summary>Takes it all at once, or nothing if there isn't enough.</summary>
    public bool TryTake(double kwh)
    {
        if (_free)
            return true;
        if (AvailableKwh < kwh)
            return false;
        double kj = kwh * PowerPrice.KilojoulesPerKwh;
        double own = Math.Min(kj, drive.StoredKj);
        drive.StoredKj -= own;
        FromBatteries(kj - own);
        return true;
    }

    /// <summary>Takes up to so many kJ out of the batteries. How many it got.</summary>
    public double FromBatteries(double kj) => kj > 0 ? Stores.Take(Batteries(), kj) : 0;

    /// <summary>Gives back what wasn't used after all, as far as there is room for it.</summary>
    public void Return(double kwh) => drive.StoredKj = Math.Max(drive.StoredKj, Math.Min(CapacityKj, drive.StoredKj + Math.Max(0, kwh) * PowerPrice.KilojoulesPerKwh));

    public void FillUp() => drive.StoredKj = Math.Max(drive.StoredKj, CapacityKj);

    /// <summary>Asks the grid for what it takes to fill up and to keep a gate open.</summary>
    public void Charge(double holdKw)
    {
        if (_free)
        {
            FillUp();
            drive.Brimful = false;
            drive.SetChargeRate(0);
            return;
        }
        drive.StoredKj = Math.Max(drive.StoredKj, 0); // what it holds for a longer jump isn't lost when a shorter one is set
        double capacity = CapacityKj;
        bool full = drive.StoredKj >= capacity - 1;
        // (What it asks for to hold a gate may be more than it has to give, while the other station does its part after all: then it stops asking until that is used up.)
        drive.Brimful = holdKw > 0 && drive.StoredKj > (drive.Brimful ? 1 : 1.05) * capacity;
        drive.SetChargeRate(drive.Brimful ? 0 : (full ? 0 : config.Drive.ChargeMW * 1000) + holdKw);
    }

    private List<ResourceContainerComponent>? _batteries;

    /// <summary>Those that give anything away. (Looked for once: that goes through every block of the ship.)</summary>
    private List<ResourceContainerComponent> Batteries() => _batteries ??= Stores.Aboard(drive, WormholeDriveComponent.Electricity).Where(Stores.Open).ToList();
}
