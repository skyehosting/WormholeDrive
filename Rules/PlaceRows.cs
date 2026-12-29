using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Makes a player's list for one drive: every place they know, how far it is, and why it can't be flown to if it can't. It asks the
/// same questions as a jump there does, so what the list offers is what the drive will do.
/// </summary>
/// <param name="nameOf">What a player is called, by the id they are kept under; null if nobody knows.</param>
/// <param name="signatures">The wormholes players have noticed; null: none.</param>
public sealed class PlaceRows(PlaceBook book, GoalBook goals, Aims aims, Func<IReadOnlyDictionary<string, StationPlace>> stations, Func<string, string?> nameOf, SignatureWatch? signatures = null)
{
    /// <summary>No panel is sent more than this.</summary>
    public const int Most = 500;

    /// <summary>What players pass on to each other; null: nothing.</summary>
    public PlaceOffers? Offers { get; init; }

    /// <summary>The id of what is picked for a drive; null: straight ahead.</summary>
    public string? Goal(string drive) => goals.Picked(drive)?.Goal;

    /// <param name="from">Where the ship is; null: in a tunnel, where no distance means anything.</param>
    /// <param name="fly">Whether the drive takes ships to places at all.</param>
    /// <param name="antenna">Whether an antenna works aboard: without one nobody flies to a wormhole they have only overheard.</param>
    /// <param name="shut">Also the player's own gates that aren't open now, every gate by itself, and what was noticed of them: a list leaves them out (<see cref="GatesShown"/>).</param>
    /// <param name="more">So many were left out: favourites and what is picked never are, then the nearest are kept.</param>
    public IReadOnlyList<PlaceRow> For(string player, string drive, Vector3D? from, bool fly, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets, out int more, bool antenna = true, bool shut = false)
    {
        var rows = new List<PlaceRow>();
        DriveGoal? set = goals.Of(drive);
        string? goal = fly ? goals.Picked(drive)?.Goal : null;
        if (fly && (goal == PlaceBook.Back ? set!.At : set?.Back) is { } back)
            rows.Add(Judged(new PlaceRow(PlaceBook.Back, "Back to where I came from", ""), "", new Goal(back, GoalKind.Point), from, rules, planets));
        PlaceRow? picked = null;
        if (goal != null && aims.Gates is { } gates && Aims.IsGate(goal) && !book.Knows(player, goal) && aims.Shares?.From(player, goal) == null)
        {
            rows.Add(picked = GateRows.Others(goals.Picked(drive)!, gates, player, nameOf, from, rules, planets));
            if (set!.From != null && aims.Find(set.By, goal) == null)
                rows[^1] = picked = picked with { Km = null, Towards = false, Why = ShareTexts.EndedWhy };
            goal = null; // (it has its row)
        }
        foreach (string id in aims.Gates?.GivenTo(player).Except(book.Known(player)).ToList() ?? [])
            if (aims.Find(player, id) is { } own)
                rows.Add(Row(player, id, own, from, fly, rules, planets));
        foreach (string id in book.Known(player).Concat(book.Points(player).Select(p => p.Id)))
            if (aims.Find(player, id) is { } place)
                rows.Add(Row(player, id, place, from, fly, rules, planets));
        rows.AddRange(Shared(player, from, fly, rules, planets));
        rows.AddRange(Offered(player, from, rules, planets));
        // (What they have noticed of a gate of their own says no more than its station's own entry does.)
        foreach (KnownTrace known in signatures?.Book.KnownBy(player).Where(k => shut || aims.Gates == null || k.Trace.End != SignatureEnd.Gate || k.Trace.Id == goal || !signatures.Own(k.Trace, player)) ?? [])
            rows.Add(Signature(known, signatures!.NameFor(known, player), from, fly, rules, planets, antenna) with { Tells = signatures.MayTell(known.Hearing) ? true : null });
        if (fly && aims.Gps is { } gps)
            foreach ((string id, GpsEntry entry) in gps.Of(player))
                rows.Add(Judged(new PlaceRow(id, entry.Name, "") { Gps = true }, "", new Goal(entry.At, GoalKind.Point), from, rules, planets));
        // Somebody else picked a place that this player doesn't know: they see that it is set, by the name it was picked by.
        if (goal != null && goal != PlaceBook.Back && rows.All(r => r.Id != goal))
            rows.Add(Others(goals.Picked(drive)!, from, rules, planets, antenna));
        if (!shut && aims.Gates is { } built)
            rows = GatesShown.Of(player, rows, built, goals.Picked(drive)?.Goal, fly);
        more = Math.Max(0, rows.Count - Most);
        // (What somebody shares, be it hundreds of places, never pushes out what is the player's own, nor do their GPS entries.)
        return more == 0 ? rows : rows.OrderByDescending(r => r.Star || r.Id == goal || r.Id == PlaceBook.Back || r.Offer == true || ReferenceEquals(r, picked)).ThenBy(r => r.Gps == true ? 2 : r.Theirs == true ? 1 : 0).ThenBy(r => r.Km ?? double.MaxValue).Take(Most).ToList();
    }

    /// <summary>What others offer a player, as this player may see it. How far it is they read, but where it is nobody is told before they take it.</summary>
    private IEnumerable<PlaceRow> Offered(string player, Vector3D? from, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets)
    {
        foreach (PlaceOffer offer in Offers?.Open(player) ?? [])
        {
            bool point = offer.Place.StartsWith(PlaceBook.Point, StringComparison.Ordinal);
            if ((point ? new FoundPlace(PlaceState.Fine, offer.Name, new Goal(offer.At, GoalKind.Point)) : aims.Found(player, offer.Place, null)) is { State: not PlaceState.Gone } place)
                yield return new PlaceRow(offer.Id, place.Name, $"{ShareTexts.From([nameOf(offer.From) ?? "somebody"])}: {(point ? "set point" : Aims.IsGate(offer.Place) ? GateSights.Nameless : "station")}")
                    { Km = Far(from, place.Where with { Zone = 0 }, rules, planets, out _), Why = ShareTexts.TakeFirst, Offer = true };
        }
    }

    /// <summary>What others share with a player, and they don't know themselves.</summary>
    private IEnumerable<PlaceRow> Shared(string player, Vector3D? from, bool fly, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets)
    {
        if (aims.Shares?.For(player) is not { Count: > 0 } shared)
            yield break;
        HashSet<string> own = [.. book.Known(player), .. book.Points(player).Select(p => p.Id), .. aims.Gates?.GivenTo(player) ?? []];
        foreach (SharedPlace one in shared)
            if (!own.Contains(one.Id) && aims.Found(player, one.Id, one.From[0]) is { } place)
            {
                PlaceRow row = Row(player, one.Id, place, from, fly, rules, planets);
                yield return row with { Own = false, Point = false, Shared = null, Gives = null, Theirs = true, Sub = $"{ShareTexts.From(one.From.Take(2).Select(p => nameOf(p) ?? "somebody"))}: {row.Sub}" };
            }
    }

    private PlaceRow Row(string player, string id, FoundPlace place, Vector3D? from, bool fly, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets)
    {
        PlaceRow row = OwnRow(player, id, place, from, fly, rules, planets);
        if (place.State != PlaceState.Gone && Offers?.May(player, id) == true)
            row = row with { Gives = true };
        if (aims.Shares is not { } shares || !shares.May(player, id))
            return row;
        bool shared = shares.Shares(player, id);
        return row with { Shared = shared, Sub = shared ? Joined(row.Sub, ShareTexts.Shared) : row.Sub };
    }

    private PlaceRow OwnRow(string player, string id, FoundPlace place, Vector3D? from, bool fly, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets)
    {
        if (aims.Gates is { } sights && Aims.IsGate(id))
            return GateRows.Of(player, id, place, sights, book, from, fly, rules, planets);
        bool point = id.StartsWith(PlaceBook.Point, StringComparison.Ordinal);
        StationPlace? station = stations().GetValueOrDefault(id);
        string own = station?.Name ?? Aims.OwnName(id), what = point ? "set point" : own == place.Name ? "station" : own; // (renamed: which one it is)
        var row = new PlaceRow(id, place.Name, what) { Star = book.Starred(player, id), Own = true, Point = point };
        if (place.State == PlaceState.Gone)
            return row with { Why = "no longer there" };
        string? gates = station is { GatesTo.Count: > 0 } ? $"gates to {string.Join(", ", station.GatesTo.Select(PlaceTexts.Short))}" : null;
        if (place.State == PlaceState.Down)
            return row with { Km = Far(from, place.Where, rules, planets, out _), Why = "its gates are down, they open again soon" };
        return fly ? Judged(row, gates, place.Where, from, rules, planets) : row with { Km = Far(from, place.Where, rules, planets, out _), Sub = Joined(what, gates) };
    }

    private PlaceRow Signature(KnownTrace known, string name, Vector3D? from, bool fly, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets, bool antenna)
    {
        bool? open = signatures!.IsOpen(known);
        var row = new PlaceRow(known.Trace.Id, name, Joined(known.Hearing.From is { } teller ? ShareTexts.From([nameOf(teller) ?? "somebody"]) : "", SignatureTexts.State(open, known.Hearing.Left)))
            { Heard = known.Hearing.Opening, Shut = open == false ? true : null, Fell = open == null ? true : null, Shows = rules.EmitSignal };
        var where = new Goal(known.Hearing.At, GoalKind.Point);
        if (fly && (known.Hearing.Was || antenna))
            return Judged(row, null, where, from, rules, planets);
        return row with { Km = Far(from, where, rules, planets, out _), Why = fly ? SignatureTexts.NeedsAntenna : null };
    }

    private PlaceRow Others(DriveGoal picked, Vector3D? from, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets, bool antenna)
    {
        var row = new PlaceRow(picked.Goal!, picked.Name, $"picked by {nameOf(picked.By) ?? "somebody else"}");
        return aims.Find(picked.By, picked.Goal!) switch
        {
            null when picked.From != null && aims.Shares?.IsGone(picked.Goal!) != true => row with { Why = ShareTexts.EndedWhy },
            null or { State: PlaceState.Gone } => row with { Why = "no longer there" },
            { Overheard: true } when !antenna => row with { Why = SignatureTexts.NeedsAntenna },
            { State: PlaceState.Down } => row with { Why = "its gates are down, they open again soon" },
            { } place => Judged(row, null, place.Where, from, rules, planets),
        };
    }

    /// <summary>Whether it can be flown to from here, how far that is, and what is to be known about it.</summary>
    /// <param name="else">Said of it if there is nothing more important.</param>
    internal static PlaceRow Judged(PlaceRow row, string? @else, Goal where, Vector3D? from, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets)
    {
        double? km = Far(from, where, rules, planets, out WayRound? way);
        if (from == null)
            return row with { Sub = Joined(row.Sub, @else) };
        double whole = (way?.Distance ?? (where.Middle - from.Value).Length()) / 1000;
        InReach reach = NextJump.Judge(whole, rules);
        if (reach == InReach.TooNear)
            return row with { Km = RoughKm.Of(whole), Why = "too near: fly there" };
        if (way == null)
            return row with { Why = "no way round the planets" };
        if (reach == InReach.TooFar)
            return row with { Km = km, Why = $"too far: {PlaceTexts.Count(NextJump.Jumps(whole, rules), "jump")}", Towards = NextJump.Leg(whole, rules) != null };
        double above = Arrival.Over(where, rules, planets);
        string? note = above > 0 ? $"on the ground: you come out {PlaceTexts.Near(above / 1000)} above it"
            : where.Kind == GoalKind.Station && where.Zone > rules.StationArrivalMetres ? "guarded: you come out outside its safe zone"
            : way.Bends.Count > 0 ? Round(way, planets) : null;
        return row with { Km = km, Sub = Joined(row.Sub, note ?? @else) };
    }

    internal static double? Far(Vector3D? from, Goal where, WormholeConfig rules, IReadOnlyCollection<PlanetReach> planets, out WayRound? way)
    {
        way = from is { } here ? Arrival.WayTo(here, where.Middle, Arrival.UsualRoom(rules), planets) : null;
        return way == null ? null : RoughKm.Of(way.Distance / 1000);
    }

    private static string Round(WayRound way, IReadOnlyCollection<PlanetReach> planets)
    {
        List<string> names = way.Bends.Select(b => planets.OrderBy(p => (p.Centre - (Vector3D)b.Centre).LengthSquared()).First().Name).Distinct().ToList();
        return $"the way leads round {string.Join(" and ", names)}";
    }

    internal static string Joined(string what, string? more) => string.Join(", ", new[] { what, more }.Where(t => !string.IsNullOrEmpty(t)));
}
