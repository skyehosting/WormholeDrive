using System.Text.Json.Serialization;

namespace WormholeDrive.Rules;

/// <summary>
/// A grid whose dampeners a wormhole held off at the moment the world was saved: it was being drawn in through an opening, or had
/// just come out of one and was let coast clear of it. Its trip is in no lane then, so the trip journal can't put it right; this does.
/// One that was about to be moved into its lane has its gyros held off as well.
/// </summary>
/// <param name="Name">The grid's name, as the journal names grids everywhere: the game gives them no name of their own that outlives a save.</param>
/// <param name="At">Where it was as the world was saved: a world loaded from that save has it exactly there.</param>
public sealed record HeldOff(string Name, Spot At)
{
    /// <summary>How far from where it was saved a grid may be found and still be taken for it, in metres: the world may run a frame or two first.</summary>
    public const double Reach = 1000;

    /// <summary>Where the gyros of it are that were off before the wormhole held them all off: every other one comes back on. Null: they weren't held.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string[]? GyrosOff { get; init; }

    /// <summary>Its dampeners were off before, and stay off.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool GyrosOnly { get; init; }

    /// <summary>The notes on a ship that is held for its trip and still stands at the entrance: the game moves it only in its next step.</summary>
    /// <param name="grids">Each grid of it: its name, where it is, and whether its dampeners were on.</param>
    /// <param name="gyrosOff">The gyros that were off, on all of them, each by its grid's name and its place there.</param>
    public static List<HeldOff> GoingIn(IEnumerable<(string Name, Spot At, bool Dampened)> grids, IReadOnlyCollection<string> gyrosOff) =>
        grids.Select(g => new HeldOff(g.Name, g.At) { GyrosOff = gyrosOff.Where(s => s.StartsWith(g.Name + "|", StringComparison.Ordinal)).ToArray(), GyrosOnly = !g.Dampened }).ToList();

    /// <summary>
    /// Which of the grids found after a load each note means: the nearest of its name within <see cref="Reach"/>, and never one grid for
    /// two notes. Null where none fits.
    /// </summary>
    /// <param name="grids">Each grid there is now: its name and where it is.</param>
    /// <returns>For each note, in order, the index of its grid in <paramref name="grids"/>, or null.</returns>
    public static int?[] Match(IReadOnlyList<HeldOff> notes, IReadOnlyList<(string Name, Spot At)> grids)
    {
        var result = new int?[notes.Count];
        var taken = new HashSet<int>();
        // The closest pairs first, so that two ships of one name, side by side, each find their own.
        var pairs = new List<(double Far, int Note, int Grid)>();
        for (int n = 0; n < notes.Count; n++)
            for (int g = 0; g < grids.Count; g++)
            {
                if (grids[g].Name != notes[n].Name)
                    continue;
                double far = Distance(grids[g].At, notes[n].At);
                if (far <= Reach)
                    pairs.Add((far, n, g));
            }
        foreach ((_, int note, int grid) in pairs.OrderBy(p => p.Far))
            if (result[note] == null && taken.Add(grid))
                result[note] = grid;
        return result;
    }

    private static double Distance(Spot a, Spot b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
}
