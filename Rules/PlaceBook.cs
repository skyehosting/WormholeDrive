using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>What it means that a player came near a station.</summary>
public enum Discovery { Known, Again, New }

/// <summary>
/// Who knows which places: stations flown past, points set, and what each player calls them, has starred and has forgotten. A list
/// belongs to the player and is the same in every ship. Where the places are and whether a drive can go there is not its business.
/// </summary>
public sealed class PlaceBook(PlacesFile file)
{
    public const string Station = "s:", Point = "p:";
    /// <summary>A gate on a player's station (<see cref="GateBook"/>).</summary>
    public const string Gate = "g:";
    /// <summary>The place a drive's ship last came from.</summary>
    public const string Back = "back";
    public const int LongestName = 40;
    private const int MostKnown = 500;

    /// <summary>A name as it is kept: one line, no signs that can't be seen, no longer than it can be read.</summary>
    public static string Clean(string? name)
    {
        string flat = string.Join(' ', new string((name ?? "").Take(4 * LongestName).Select(c => char.IsControl(c) || char.GetUnicodeCategory(c) is System.Globalization.UnicodeCategory.Format or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator ? ' ' : c).ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (flat.Length <= LongestName)
            return flat;
        // (Never half of a sign that takes two.)
        return flat[..(char.IsHighSurrogate(flat[LongestName - 1]) ? LongestName - 1 : LongestName)].TrimEnd();
    }

    public IReadOnlyList<string> Known(string player) => Of(player)?.Known ?? [];
    public IReadOnlyList<SetPoint> Points(string player) => Of(player)?.Points ?? [];
    public SetPoint? PointOf(string player, string id) => Of(player)?.Points.FirstOrDefault(p => p.Id == id);
    public bool Knows(string player, string id) => Of(player) is { } own && (own.Known.Contains(id) || own.Points.Any(p => p.Id == id)) || Given(player, id);
    /// <summary>Whether a place stands in a player's list without having been found: gates of their own and of their faction.</summary>
    public Func<string, string, bool> Given { get; set; } = (_, _) => false;
    /// <summary>One of those that they have forgotten all the same.</summary>
    public bool Hidden(string player, string id) => Of(player)?.Hidden.Contains(id) == true;
    /// <summary>What was forgotten while they were beside it, and where they still are.</summary>
    public IReadOnlyList<string> Near(string player) => Of(player)?.Near ?? [];
    /// <summary>A player's favourites, in the order they were starred.</summary>
    public IReadOnlyList<string> Stars(string player) => Of(player)?.Stars ?? [];
    public bool Starred(string player, string id) => Of(player)?.Stars.Contains(id) == true;

    /// <summary>What a player calls a place; null: by its own name.</summary>
    public string? NameOf(string player, string id) => PointOf(player, id)?.Name ?? Of(player)?.Names.GetValueOrDefault(id);

    /// <summary>A player is near a station, aboard a ship that notices it.</summary>
    public Discovery Discover(string player, string id)
    {
        PlayerPlaces own = Make(player);
        if (own.Known.Contains(id) || own.Near.Contains(id))
            return Discovery.Known;
        if (own.Known.Count >= MostKnown)
            own.Known.RemoveAt(Math.Max(0, own.Known.FindIndex(k => !own.Stars.Contains(k)))); // the oldest one without a star
        own.Known.Add(id);
        own.Hidden.Remove(id);
        if (own.Met.Contains(id))
            return Discovery.Again;
        own.Met.Add(id);
        return Discovery.New;
    }

    /// <summary>A player is away from a station again: if it was forgotten, it may be found anew.</summary>
    public void Away(string player, string id) => Of(player)?.Near.Remove(id);

    /// <summary>Sets a point. Null: the player has as many as the rules allow.</summary>
    /// <param name="name">Empty: it gets a number.</param>
    public SetPoint? Mark(string player, Vector3D at, string? name, int most)
    {
        PlayerPlaces own = Make(player);
        if (own.Points.Count >= most)
            return null;
        var point = new SetPoint($"{Point}{file.NextPoint++}", Clean(name) is { Length: > 0 } given ? given : Numbered(own), at);
        own.Points.Add(point);
        return point;
    }

    /// <summary>Takes a place out of a player's list. A station comes back when they come by again; a point is gone.</summary>
    /// <param name="near">They are beside it at this moment.</param>
    public bool Forget(string player, string id, bool near)
    {
        bool given = Given(player, id);
        if ((given ? Make(player) : Of(player)) is not { } own || !own.Known.Remove(id) && own.Points.RemoveAll(p => p.Id == id) == 0 && !given)
            return false;
        if (given)
            own.Hidden.Add(id);
        own.Stars.Remove(id);
        own.Names.Remove(id);
        own.Shared.Remove(id);
        if (near && (id.StartsWith(Station) || id.StartsWith(Gate)) && !own.Near.Contains(id))
            own.Near.Add(id);
        return true;
    }

    /// <summary>These places are no more: they go out of players' lists, with the names and the stars they gave them.</summary>
    /// <param name="whose">Whether a place goes out of a player's list. (Asked only about those that are in it.)</param>
    public void Drop(IReadOnlySet<string> gone, Func<string, string, bool> whose)
    {
        if (gone.Count == 0)
            return;
        foreach ((string player, PlayerPlaces own) in file.Players)
            foreach (string id in own.Known.Concat(own.Met).Concat(own.Hidden).Concat(own.Names.Keys).Concat(own.Stars).Where(gone.Contains).ToHashSet().Where(id => whose(player, id)))
            {
                foreach (List<string> ids in new[] { own.Known, own.Met, own.Stars, own.Near, own.Hidden })
                    ids.Remove(id);
                own.Names.Remove(id);
            }
    }

    /// <summary>Gives a place the name a player wants to read; an empty one brings its own name back.</summary>
    public bool Rename(string player, string id, string? name, bool shared = false)
    {
        if (!shared && !Knows(player, id))
            return false;
        PlayerPlaces own = Make(player);
        string clean = Clean(name);
        int point = own.Points.FindIndex(p => p.Id == id);
        if (point >= 0)
            own.Points[point] = own.Points[point] with { Name = clean.Length > 0 ? clean : Numbered(own, but: id) };
        else if (clean.Length > 0)
            own.Names[id] = clean;
        else
            own.Names.Remove(id);
        return true;
    }

    /// <summary>Stars a place, or takes its star away.</summary>
    /// <param name="shared">It isn't in their own list, but somebody shares it with them.</param>
    public bool Star(string player, string id, bool shared = false)
    {
        if (!shared && !Knows(player, id))
            return false;
        List<string> stars = Make(player).Stars;
        if (!stars.Remove(id))
            stars.Add(id);
        return true;
    }

    /// <summary>So many seconds have gone by: who has been away for longer than the rules keep a list loses it.</summary>
    /// <param name="here">The players who are in the world.</param>
    /// <param name="days">0: lists are kept for ever.</param>
    public void Pass(double seconds, IReadOnlySet<string> here, double days)
    {
        foreach ((string player, PlayerPlaces own) in file.Players.ToList())
        {
            own.Away = here.Contains(player) ? 0 : own.Away + seconds;
            if (days > 0 && own.Away > days * 86_400 || own is { Known.Count: 0, Met.Count: 0, Points.Count: 0, Names.Count: 0, Hidden.Count: 0, Stars.Count: 0, Offers.Count: 0, Rest: null } && !here.Contains(player))
                file.Players.Remove(player);
        }
    }

    /// <summary>For testing: all that is kept of a player, in one line.</summary>
    public string Written(string player) => Of(player) is { } own ? PlacesFile.Line(own) : "nothing";

    /// <summary>For testing: a player's whole list goes.</summary>
    public void Clear(string player) => file.Players.Remove(player);

    private static string Numbered(PlayerPlaces own, string? but = null) =>
        Enumerable.Range(1, own.Points.Count + 1).Select(n => $"Point {n}").First(n => !own.Points.Any(p => p.Id != but && p.Name == n));

    private PlayerPlaces? Of(string player) => file.Players.GetValueOrDefault(player);

    private PlayerPlaces Make(string player) => Of(player) ?? (file.Players[player] = new PlayerPlaces());
}
