using System.Text.Json.Serialization;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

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
    /// <summary>The bends of its way round planets. Left out for a straight one, as it was before 0.9.2.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Bend[]? Round { get; init; }
    /// <summary>The way its entrance leads, along which its lane lies: not the way its exit leads, which may be another. Null in a note
    /// written before 0.9.0.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Spot? Way { get; init; }
    /// <summary>The names (GateId) of the one or two drives whose tunnel it is in, so that it is still theirs after the world was loaded
    /// again. Null in one without a drive, and in a note written before 0.9.0.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? Owners { get; init; }
    /// <summary>Its tunnel is a gate's between two stations, or lies behind one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool OwnersGate { get; init; }
    /// <summary>The kind of drive that opened its tunnel. Null in an older note: see <see cref="Drive"/>. (How long the trip itself
    /// takes is written down: <see cref="Seconds"/>.)</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DriveSize? Kind { get; init; }
    /// <summary>The same, and for an older note what it most likely was: a station's behind a gate or where no drive is named, else a large one.</summary>
    [JsonIgnore]
    public DriveSize Drive => Kind ?? (OwnersGate || Owners is not { Length: > 0 } ? DriveSize.Station : DriveSize.Large);
    /// <summary>The place its wormhole was opened to. Null: straight ahead, and in a note written before 0.9.2.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GoalNote? Goal { get; init; }
    /// <summary>Where across the entrance (X) and up (Y) from its middle it went in, to come out there (<see cref="PlaceAcross"/>). Null: it comes out
    /// through the middle, as one with a note written before 0.9.6 does.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Spot? Aside { get; init; }
    /// <summary>Where on the way that all in its tunnel fly its trip began, and which way that was (<see cref="SharedWay"/>): it flies on along the same one.
    /// Null in a note written before 0.13.6: then it has a way of its own.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Begins { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Route { get; init; }
    /// <summary>Its tunnel was ended with it inside, and this is where it comes out: written down in the moment that was decided, so that a
    /// save made before it is out brings it out there too, and not at the exit. Null: it is on its way as planned.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Spot? DropAt { get; init; }
    /// <summary>The way it faces there.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Spot? DropAxis { get; init; }
    /// <summary>What ended it: a word of <see cref="Rules.DropWhy"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DropWhy { get; init; }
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
