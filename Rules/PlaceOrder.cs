namespace WormholeDrive.Rules;

/// <summary>One line of the list as it is drawn: a heading (no row), what stands under one with nothing in it (a note), or a place.</summary>
public readonly record struct PlaceLine(string Heading, PlaceRow? Row, string? Note = null);

/// <summary>
/// In which order a player's places stand: blind, where the ship came from, what others offer them, favourites, what is in reach, open wormholes, who dropped
/// out of a tunnel, wormholes that have closed, the player's own GPS entries, what is out of reach; in each the nearest first, of wormholes the newest. While somebody points at the list nothing in it moves, so that nobody picks the wrong place because the ship did.
/// </summary>
public static class PlaceOrder
{
    public const string Favourites = "Favourites", InReach = "In reach", OutOfReach = "Out of reach", Others = "Others", Signatures = "Open wormholes", Fallen = "Dropped out of a tunnel", Closed = "Closed wormholes", Offers = "Offered to you", Gps = "Your GPS entries";
    /// <summary>The first line: no place at all.</summary>
    public static readonly PlaceRow Ahead = new("", "Blind", "straight ahead, as far as the slider says");

    /// <summary>So many of the player's GPS entries stand there without being asked for: of those that can be flown to the nearest.</summary>
    public const int FewGps = 5;

    /// <param name="picks">Whether anything can be picked in this list.</param>
    /// <param name="noWormholes">What stands under "Open wormholes" while there are none; null: then the heading isn't there either.</param>
    /// <param name="noGps">The same for the player's GPS entries.</param>
    public static List<PlaceLine> Lines(IReadOnlyCollection<PlaceRow> rows, bool picks, string? noWormholes = null, string? noGps = null)
    {
        IEnumerable<PlaceRow> all = picks ? rows.Prepend(Ahead) : rows;
        var lines = new List<PlaceLine>();
        var empty = new Queue<(int Group, string Heading, string Note)>();
        if (noWormholes != null)
            empty.Enqueue((5, Signatures, noWormholes));
        if (noGps != null)
            empty.Enqueue((8, Gps, noGps));
        foreach (IGrouping<int, PlaceRow> group in all.GroupBy(r => Group(r, picks)).OrderBy(g => g.Key))
        {
            Pass(group.Key);
            if (group.Key > 1 && (picks || lines.Count > 0 || group.Key is 2 or 3 or 5 or 6 or 7 or 8)) // (all that is known and nothing else needs no heading)
                lines.Add(new PlaceLine(group.Key switch { 2 => Offers, 3 => Favourites, 4 => picks ? InReach : Others, 5 => Signatures, 6 => Fallen, 7 => Closed, 8 => Gps, _ => OutOfReach }, null));
            foreach (PlaceRow row in group.OrderByDescending(r => r.Heard ?? 0).ThenBy(r => r.Km ?? double.MaxValue).ThenBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(r => r.Id, StringComparer.Ordinal))
                lines.Add(new PlaceLine("", row));
        }
        Pass(int.MaxValue);
        return lines;

        // Those that come before this group have nothing in them.
        void Pass(int group)
        {
            while (empty.TryPeek(out var next) && next.Group <= group)
            {
                empty.Dequeue();
                if (next.Group < group)
                    lines.AddRange([new PlaceLine(next.Heading, null), new PlaceLine("", null, next.Note)]);
            }
        }
    }

    /// <summary>With only a few of the player's GPS entries, unless they want to see them all: there may be hundreds. What is picked stays.</summary>
    public static IReadOnlyCollection<PlaceRow> Folded(IReadOnlyCollection<PlaceRow> rows, bool gps, string? goal)
    {
        if (gps)
            return rows;
        HashSet<string> few = rows.Where(r => r.Gps == true).OrderBy(r => r.Why != null).ThenBy(r => r.Km ?? double.MaxValue).ThenBy(r => r.Id, StringComparer.Ordinal).Take(FewGps).Select(r => r.Id).ToHashSet();
        return rows.Where(r => r.Gps != true || r.Id == goal || few.Contains(r.Id)).ToList();
    }

    /// <summary>The same lines as they stand, with what is known of them now. What has gone goes; what is new waits until nobody points at the list.</summary>
    public static List<PlaceLine> Held(IReadOnlyList<PlaceLine> before, IReadOnlyCollection<PlaceRow> rows)
    {
        Dictionary<string, PlaceRow> now = rows.ToDictionary(r => r.Id);
        now[Ahead.Id] = Ahead;
        return before.Where(l => l.Row == null || now.ContainsKey(l.Row.Id)).Select(l => l.Row == null ? l : l with { Row = now[l.Row.Id] }).ToList();
    }

    private static int Group(PlaceRow row, bool picks) => row.Id == Ahead.Id ? 0 : row.Id == PlaceBook.Back ? 1 : row.Offer == true ? 2 : row.Gps == true ? 8
        : row.Heard != null ? row.Fell == true ? 6 : row.Shut == true ? 7 : 5 : row.Star ? 3 : row.Open == true ? 5 : row.Why == null || !picks ? 4 : 9;
}
