namespace WormholeDrive.Rules;

/// <summary>A place that others share with a player.</summary>
/// <param name="From">Who does, by the ids they are kept under; one at least.</param>
public readonly record struct SharedPlace(string Id, IReadOnlyList<string> From);

/// <summary>
/// The places players share with their faction. Nothing is copied: each time somebody looks it is asked who is in whose faction, so
/// whoever leaves, stops sharing or forgets the place takes it out of the others' lists at once. And a place is shared with the people
/// it was shared with: whoever goes over to another faction doesn't bring it along.
/// </summary>
/// <param name="together">Whether two players are one and the same, or in one faction.</param>
/// <param name="everybody">All players this world knows, also those who are away.</param>
public sealed class SharedPlaces(PlacesFile file, PlaceBook book, Func<WormholeConfig> config, Func<string, string, bool> together, Func<IEnumerable<string>> everybody)
{
    /// <summary>So many places one player can share, and so many shared ones are looked at for one list: each is measured anew every few seconds.</summary>
    public const int Most = 100, MostSeen = 1000;
    private const int Sample = 20; // of the people it is shared with so many are remembered: enough to tell one faction from another

    /// <summary>Whether a player may be told of a place at all: the owner of a gate says who finds it, whoever shares it.</summary>
    public Func<string, string, bool> MayKnow { get; set; } = (_, _) => true;
    /// <summary>A player is among other people now, and what they shared with the ones before is shared no longer: so many places.</summary>
    public event Action<string, int>? Ended;

    /// <summary>Whether a player shares a place.</summary>
    public bool Shares(string player, string id) => config().SharePlaces && Of(player)?.Shared.Contains(id) == true;

    /// <summary>Whether a player may share a place: one of their own list, and not one that was only shared with them.</summary>
    public bool May(string player, string id) => config().SharePlaces && book.Knows(player, id) && MayKnow(player, id) && !book.Given(player, id); // (a gate of their faction's is in everybody's list already)

    /// <summary>Shares a place with the player's faction, or stops it.</summary>
    /// <returns>Whether it is shared now. Null: they can't, or share as many as they may (<see cref="HasRoom"/>).</returns>
    public bool? Toggle(string player, string id)
    {
        if (!May(player, id) || Of(player) is not { } own)
            return null;
        bool was = own.Shared.Contains(id);
        if (own.Shared.Count > 0)
            Look(player); // (what they shared among other people goes first)
        if (own.Shared.Remove(id))
        {
            if (own.Shared.Count == 0)
                own.Mates.Clear();
            return false;
        }
        if (was)
            return false; // (it has gone with the rest just now: whoever stops sharing it doesn't share it with the new people)
        if (!HasRoom(player))
            return null;
        if (own.Shared.Count == 0)
            own.Mates = MatesOf(player);
        own.Shared.Add(id);
        return true;
    }

    public bool HasRoom(string player) => Of(player) is not { } own || own.Shared.Count < Most;

    /// <summary>Whether anybody else is in a player's faction.</summary>
    public bool HasMates(string player) => MatesOf(player).Count > 0;

    /// <summary>Whether a set point has been deleted by whoever set it, and hasn't only stopped being shared.</summary>
    public bool IsGone(string id) => id.StartsWith(PlaceBook.Point, StringComparison.Ordinal) && !file.Players.Values.Any(p => p.Points.Any(s => s.Id == id));

    /// <summary>Who shares a place with a player; null: nobody.</summary>
    public string? From(string player, string id)
    {
        if (!config().SharePlaces || !MayKnow(player, id) || book.Hidden(player, id))
            return null;
        foreach ((string other, PlayerPlaces own) in file.Players)
            if (other != player && own.Shared.Contains(id) && book.Knows(other, id) && With(other, own, player))
                return other;
        return null;
    }

    /// <summary>All places others share with a player, each once. Those they know themselves are among them.</summary>
    public IReadOnlyList<SharedPlace> For(string player)
    {
        if (!config().SharePlaces)
            return [];
        var found = new Dictionary<string, List<string>>();
        foreach ((string other, PlayerPlaces own) in file.Players)
        {
            if (own.Shared.Count == 0 || other == player || !With(other, own, player))
                continue;
            HashSet<string> knows = [.. own.Known, .. own.Points.Select(p => p.Id)];
            foreach (string id in own.Shared)
                if (knows.Contains(id) && MayKnow(player, id) && !book.Hidden(player, id))
                    if (found.TryGetValue(id, out List<string>? from))
                        from.Add(other);
                    else if (found.Count < MostSeen)
                        found[id] = [other];
        }
        return found.Select(f => new SharedPlace(f.Key, f.Value)).ToList();
    }

    /// <summary>
    /// Looks whether somebody who shares places is still among the people they share them with. Being in no faction at all changes nothing:
    /// they may be on their way back, or the game can't say yet.
    /// </summary>
    public void Look(string player)
    {
        if (Of(player) is not { Shared.Count: > 0 } own)
            return;
        int still = own.Mates.Count(m => together(player, m));
        if (still == Sample || MatesOf(player) is not { Count: > 0 } now)
            return;
        if (2 * still >= own.Mates.Count)
        {
            own.Mates = now;
            return;
        }
        int many = own.Shared.Count;
        own.Shared.Clear();
        own.Mates.Clear();
        Ended?.Invoke(player, many);
    }

    /// <summary>Everybody who shares something.</summary>
    public IReadOnlyCollection<string> Sharers() => file.Players.Where(p => p.Value.Shared.Count > 0).Select(p => p.Key).ToList();

    /// <summary>Takes out what points to a place that is no more: stars and names others gave a point its owner has deleted, and shares of forgotten places.</summary>
    public void Tidy()
    {
        HashSet<string> points = [.. file.Players.Values.SelectMany(p => p.Points).Select(p => p.Id)];
        bool Over(string id) => id.StartsWith(PlaceBook.Point, StringComparison.Ordinal) && !points.Contains(id);
        foreach ((string player, PlayerPlaces own) in file.Players)
        {
            own.Stars.RemoveAll(Over);
            foreach (string id in own.Names.Keys.Where(Over).ToList())
                own.Names.Remove(id);
            if (own.Shared.RemoveAll(id => !book.Knows(player, id)) > 0 && own.Shared.Count == 0)
                own.Mates.Clear();
        }
    }

    private bool With(string sharer, PlayerPlaces own, string player)
    {
        if (!together(sharer, player))
            return false;
        if (!own.Mates.Contains(player))
            Look(sharer); // (they have come together since: by whose coming?)
        return own.Shared.Count > 0;
    }

    private List<string> MatesOf(string player) => everybody().Where(p => p != player && together(player, p)).Take(Sample).ToList();
    private PlayerPlaces? Of(string player) => file.Players.GetValueOrDefault(player);
}
