using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>One that is let out of an exit.</summary>
/// <param name="Ready">When its own trip is over; or, for one that is out, when it was let out.</param>
/// <param name="Half">Half its length.</param>
/// <param name="Speed">How fast it comes out.</param>
/// <param name="Aside">Its place across the exit (<see cref="PlaceAcross"/>).</param>
/// <param name="Wide">How far it reaches to the side. Infinite where nobody knows its place: then all wait for it.</param>
public readonly record struct InTurn(double Ready, double Half, double Speed, Vector3D Aside = default, double Wide = double.PositiveInfinity)
{
    /// <summary>When it went in.</summary>
    public double TakenIn { get; init; }

    /// <summary>The two don't fit beside each other, so one has to wait for the other.</summary>
    public bool Waits(in InTurn other) => !((Aside - other.Aside).Length() >= Wide + other.Wide + ExitQueue.Spare);
}

/// <summary>
/// When those in a tunnel are let out of it: one after another where they would touch, each once its own trip is over and those before are clear
/// of the exit. The server's own sums (Game/Server/TripRunner.cs, Fly and WayOut; <see cref="ExitQueue"/>), so that a player's game knows when its ship's turn is.
/// </summary>
public static class LetOut
{
    /// <summary>How long the next has to wait after a ship is let out.</summary>
    /// <param name="deep">How far behind the exit its bow is then (Doorway.Deep); null where it is put before the exit.</param>
    public static double Clears(double half, double? deep, double speed) => Math.Min(15, (deep is { } d ? 2 * half + d : 0) / Math.Max(speed, 1) + 1);

    /// <summary>
    /// How fast another is let out, by how fast it went in: as fast, but not below 50 (WormholeConfig.ExitSpeedFor). Unless the player's own
    /// trip says that this server lets all out at one speed.
    /// </summary>
    public static double Speed(double speedIn, double mineIn, double mineOut) => Math.Abs(mineOut - Math.Max(50, mineIn)) < 2 ? Math.Max(50, speedIn) : mineOut;

    /// <summary>
    /// How long another's trip is, by the player's own. The far end of a ship's wormhole takes its time to form, and whoever goes in
    /// meanwhile arrives as it is ready: together. Else every trip through one tunnel is as long as the way.
    /// </summary>
    /// <param name="later">How much later than the player it was taken in; below 0 for one before.</param>
    public static double Seconds(double mine, double later, bool gate) =>
        gate || mine >= new ExitCue(MouthCycle.ShipOpeningSeconds, 2).Lead - 0.01 ? mine : Math.Max(3, mine - later);

    /// <summary>For so long before one is let out it runs on ahead of the others, if there are any behind to see it go (Course.Running).</summary>
    public static double Parting(double seconds) => Math.Min(4, 0.5 * seconds);

    /// <summary>From when on nobody who was let out before is in a ship's way.</summary>
    public static double Free(in InTurn ship, double? deep, IReadOnlyList<InTurn> before)
    {
        double free = double.NegativeInfinity;
        foreach (InTurn last in before)
        {
            double clears = Clears(last.Half, deep, last.Speed);
            free = Math.Max(free, last.Ready + (ship.Waits(last) ? clears : Math.Min(ship.TakenIn - last.TakenIn, clears)));
        }
        return free;
    }

    /// <summary>When each of those in a lane is let out: in the order they fly in, one at a time but for those who fit beside each other.</summary>
    /// <param name="before">Those let out already.</param>
    /// <param name="line">The first of them first.</param>
    public static double[] Turns(double now, double? deep, IReadOnlyList<InTurn> before, IReadOnlyList<InTurn> line)
    {
        List<InTurn> out1 = [.. before];
        foreach (InTurn ship in line)
            out1.Add(ship with { Ready = Math.Max(now, Math.Max(ship.Ready, Free(ship, deep, out1))) });
        return [.. out1.Skip(before.Count).Select(s => s.Ready)];
    }
}
