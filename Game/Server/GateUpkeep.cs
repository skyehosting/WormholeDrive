using SE2Core;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// How the two drives of a station gate carry it together (<see cref="SharedLoad"/>): who pays how much power, whose core takes how
/// much of the heat, and who has left it to the other for now.
/// </summary>
internal sealed class GateUpkeep(Func<WormholeConfig> config)
{
    private sealed class Side
    {
        /// <summary>It has no coolant: the other one's core takes all of the heat until it has some again.</summary>
        public bool Resting;
        public double LookAgain;
        /// <summary>It can't give its half of the power just now.</summary>
        public bool Low;
        public long Flows = -1;
        public double FlowedAt;
        public bool SaidPaused;
    }

    private const double StandsStill = 5; // seconds without a word from its station's power grid
    private readonly Dictionary<WormholeDriveComponent, Side> _sides = new();

    private Side Of(WormholeDriveComponent drive)
    {
        if (!_sides.TryGetValue(drive, out Side? side))
            _sides[drive] = side = new Side();
        return side;
    }

    /// <summary>The drive is gone, or begins afresh with another gate.</summary>
    public void Forget(WormholeDriveComponent drive) => _sides.Remove(drive);

    public static WormholeDriveComponent OtherOf(Wormhole gate, WormholeDriveComponent drive) => gate.Drive == drive ? gate.Partner! : gate.Drive!;

    private DrivePower PowerOf(WormholeDriveComponent drive) => new(drive, config().For(drive.Size));

    // ---- Heat ----

    /// <summary>Whether a drive's core can take heat: it works, hasn't shut down, and isn't resting for want of coolant.</summary>
    public bool Cools(WormholeDriveComponent drive) => drive.Working && !drive.Heat.Tripped && !Of(drive).Resting;

    private static bool Runs(WormholeDriveComponent drive) => drive.Working && !drive.Heat.Tripped;

    /// <summary>Whether either core can take any heat at all.</summary>
    public static bool AnyCoreRuns(Wormhole gate) => Runs(gate.Drive!) || Runs(gate.Partner!);

    public double ShareOfHeat(Wormhole gate, WormholeDriveComponent drive)
    {
        WormholeDriveComponent other = OtherOf(gate, drive);
        return SharedLoad.ShareOfHeat(Cools(drive), Runs(drive), Cools(other), Runs(other));
    }

    /// <summary>A drive has run out of coolant: the other one takes over, if it can.</summary>
    public bool HandOver(Wormhole gate, WormholeDriveComponent drive, double now)
    {
        WormholeDriveComponent other = OtherOf(gate, drive);
        if (!Cools(other) || other.Heat.Overloading)
            return false;
        Side side = Of(drive);
        (side.Resting, side.LookAgain) = (true, now + 5);
        return true;
    }

    /// <summary>Whether a drive that rests takes its half again: it has coolant for a while once more. Looked at every few seconds.</summary>
    /// <param name="holds">How many degrees its coolant could take away.</param>
    /// <param name="wanted">How many it should be able to, at the least.</param>
    public bool Resumes(WormholeDriveComponent drive, double now, Func<double> holds, Func<double> wanted)
    {
        Side side = Of(drive);
        if (!side.Resting || now < side.LookAgain || drive.Heat.Hot)
            return false;
        side.LookAgain = now + 5;
        side.Resting = holds() < wanted();
        return !side.Resting;
    }

    public bool Resting(WormholeDriveComponent drive) => _sides.TryGetValue(drive, out Side? side) && side.Resting;

    // ---- Power ----

    /// <summary>
    /// Whether a station stands still: its power grid, which tells a drive many times a second what it gets, has said nothing for
    /// seconds. The game itself never does that to a station; something that rests what no player is near might.
    /// </summary>
    public bool StandsStillAt(WormholeDriveComponent drive, double now)
    {
        Side side = Of(drive);
        if (drive.Flows != side.Flows || !drive.Working) // (one that is switched off asks for nothing, and may well hear nothing)
        {
            (side.Flows, side.FlowedAt) = (drive.Flows, now);
            return false;
        }
        bool still = drive.Flows > 0 && now - side.FlowedAt > StandsStill;
        if (still && !side.SaidPaused)
        {
            side.SaidPaused = true;
            Log.Write($"The power grid round {drive.Name} stands still, as if something had paused that station. {(config().KeepPausedGates ? "Its half of the gate's power is taken as given until it goes on." : "Its gate goes on from what its drive holds. Set KeepPausedGates to true to take its power as given meanwhile.")}");
        }
        return still;
    }

    /// <summary>What a drive should ask its station for to carry its part, in kW: half, or all of it while the other one can't give its half.</summary>
    public double Asks(Wormhole gate, WormholeDriveComponent drive, double kilowatts)
    {
        WormholeDriveComponent other = OtherOf(gate, drive);
        Side side = Of(other);
        double lasts = other.StoredKj / Math.Max(1e-6, kilowatts / 2); // seconds of its half
        side.Low = !other.Working || lasts < (side.Low ? 30 : 5);      // (so it doesn't go to and fro)
        return kilowatts * SharedLoad.Share(drive.Working, !side.Low);
    }

    /// <summary>Whether a drive's part is taken as given: its station is paused, or it costs nothing there.</summary>
    private bool Gives(WormholeDriveComponent drive, double now) =>
        StandsStillAt(drive, now) && config().KeepPausedGates && drive.Working || drive.Working && FreeOfCost.For(drive.World, drive.Entity);

    /// <summary>Takes what a gate used in this time out of its two drives, and out of the batteries if they run dry. False if it couldn't all be had.</summary>
    public bool Pay(Wormhole gate, double kilowatts, double seconds, double now)
    {
        WormholeDriveComponent a = gate.Drive!, b = gate.Partner!;
        double need = kilowatts * seconds;
        bool givesA = Gives(a, now), givesB = Gives(b, now);
        (double fromA, double fromB, double missing) = SharedLoad.Draw(need, givesA ? need : a.Working ? a.StoredKj : 0, givesB ? need : b.Working ? b.StoredKj : 0);
        if (!givesA)
            a.StoredKj -= fromA;
        if (!givesB)
            b.StoredKj -= fromB;
        if (missing <= 1e-6 * need)
            return true;
        if (!config().DrainBatteries)
            return false;
        // Out of the batteries of both, some seconds' worth at once: looking for them means going through a whole station.
        double wanted = Math.Max(missing, 5 * kilowatts), got = 0;
        foreach (WormholeDriveComponent drive in new[] { a, b })
            if (drive.Working && PowerOf(drive).FromBatteries(wanted - got) is var taken and > 0)
            {
                drive.StoredKj += taken;
                got += taken;
            }
        if (got < missing)
            return false;
        double ofA = Math.Min(a.StoredKj, missing);
        a.StoredKj -= ofA;
        b.StoredKj -= missing - ofA;
        return true;
    }

    /// <summary>Takes what it costs to open a gate from both, or nothing from either.</summary>
    public bool PayToOpen(WormholeDriveComponent a, WormholeDriveComponent b, double kwh, out double has)
    {
        DrivePower one = PowerOf(a), two = PowerOf(b);
        (double ofA, double ofB) = (one.AvailableKwh, two.AvailableKwh);
        has = ofA + ofB;
        (double fromA, double fromB, double missing) = SharedLoad.Draw(kwh, ofA, ofB);
        return missing <= 0 && one.TryTake(fromA) && two.TryTake(fromB);
    }
}
