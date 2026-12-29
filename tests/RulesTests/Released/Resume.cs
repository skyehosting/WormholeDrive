// As released in 0.8.33, word for word but for the namespace: what older games and saves make of today's text (OldFriendsTests). Never changed.
using Keen.VRage.Library.Mathematics;

using WormholeDrive.Rules;

namespace WormholeDrive.Released;

/// <summary>One ship's trip as it is written down when it starts: enough to fly on from wherever a save caught it.</summary>
/// <param name="Entered">When, in seconds since its tunnel was dug.</param>
/// <param name="Entrance">The middle of the mouth it went in through.</param>
public sealed record TripNote(double Entered, double Seconds, double Cruise, double Home, double Behind, double Wide, double Size, int Seed, double SpeedIn, double SpeedOut,
    bool Dark, Spot Entrance, double Radius, double ExitSpeed, double Kilometres, string[] GyrosOff, string[] Dampened)
{
    /// <summary>It is what was left of a ship the wormhole shut on.</summary>
    public bool Wreck { get; init; }
    /// <summary>It was held steady in its lane (the ShipsSway setting off): it neither swayed nor leant, so how it is turned has no lean
    /// in it to take off. A note written before 0.8.23 doesn't say so: then it swayed.</summary>
    public bool Still { get; init; }
    public Course Course => new(Home, Behind, Seconds, Wide, Size, Seed) { SpeedIn = SpeedIn, SpeedOut = SpeedOut };
    /// <summary>Where it is along its lane so long after the tunnel was dug.</summary>
    public double Along(double since) => Cruise * since + Course.Along(since - Entered, free: false);
}

/// <summary>
/// Tells from where ships stand in a lane how far each has come. The clock of a world that was saved and loaded says nothing
/// about it, and any save may be loaded, however old; but a ship's place in its lane is the same clock.
/// </summary>
public static class Resume
{
    private const double Doubt = 6; // seconds they may differ by and still be one tunnel

    /// <param name="notes">Every trip that ever used the lane since it was dug.</param>
    /// <param name="along">Where the ships found in it are, in metres along it from its middle.</param>
    /// <returns>For each ship, its note and how many seconds it has been on its way; null if they don't belong together.</returns>
    public static (TripNote Note, double Elapsed)[]? Match(IReadOnlyCollection<TripNote> notes, IReadOnlyList<double> along)
    {
        List<TripNote> line = notes.OrderByDescending(n => n.Home).ToList(); // nobody overtakes: their order is their place in the line
        int[] ships = Enumerable.Range(0, along.Count).OrderByDescending(i => along[i]).ToArray();
        (TripNote, double)[]? best = null;
        double least = Doubt;
        for (int from = 0; from + ships.Length <= line.Count; from++)
        {
            // Those gone out before and those not yet in are no longer, or not yet, in the lane.
            double[] since = ships.Select((ship, k) => When(line[from + k], along[ship])).ToArray();
            double apart = since.Max() - since.Min();
            double outside = ships.Select((ship, k) => Math.Abs(line[from + k].Along(since[k]) - along[ship])).Max() / 100;
            double now = since.Average();
            // Whoever else was in there at that moment should have been found too.
            int missing = line.Where((n, i) => (i < from || i >= from + ships.Length) && now > n.Entered + 0.2 && now < n.Entered + n.Seconds - 0.2).Count();
            double doubt = apart + outside + missing;
            if (doubt >= least)
                continue;
            least = doubt;
            best = new (TripNote, double)[ships.Length];
            for (int k = 0; k < ships.Length; k++)
                best[ships[k]] = (line[from + k], Math.Clamp(now - line[from + k].Entered, 0, line[from + k].Seconds));
        }
        return best;
    }

    /// <summary>How long after the tunnel was dug a trip was this far along, held within the time it was in there.</summary>
    private static double When(TripNote note, double along)
    {
        double low = note.Entered, high = note.Entered + note.Seconds;
        for (int i = 0; i < 50; i++)
        {
            double middle = (low + high) / 2;
            if (note.Along(middle) < along)
                low = middle;
            else
                high = middle;
        }
        return (low + high) / 2;
    }
}
