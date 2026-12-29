namespace WormholeDrive.Rules;

/// <summary>
/// The next or the previous of a player's favourites, for a hotbar: a trader's round without opening the panel. They follow each other
/// as they were starred, not by how near they are, which changes with every jump; what can't be flown to from here is passed over.
/// </summary>
public static class FavouriteRound
{
    /// <param name="stars">The favourites, in their order.</param>
    /// <param name="rows">The player's list as it reads here and now.</param>
    /// <param name="last">Where the round has got to; null, or no favourite: it begins.</param>
    /// <returns>The one to pick and its number, from 1. Null: none can be flown to.</returns>
    public static (PlaceRow Row, int Number)? Next(IReadOnlyList<string> stars, IEnumerable<PlaceRow> rows, string? last, bool back)
    {
        Dictionary<string, PlaceRow> open = rows.Where(r => r is { Star: true, Why: null }).ToDictionary(r => r.Id);
        int at = last == null ? -1 : stars.IndexOf(last), step = back ? -1 : 1;
        if (at < 0)
            at = back ? stars.Count : -1;
        for (int i = 1; i <= stars.Count; i++)
        {
            int next = ((at + i * step) % stars.Count + stars.Count) % stars.Count;
            if (open.TryGetValue(stars[next], out PlaceRow? row))
                return (row, next + 1);
        }
        return null;
    }

    private static int IndexOf(this IReadOnlyList<string> list, string one)
    {
        for (int i = 0; i < list.Count; i++)
            if (list[i] == one)
                return i;
        return -1;
    }

    public const string None = "You have no favourites yet. Star a place in the generator's list.";
    public const string NoneInReach = "None of your favourites can be flown to from here.";
    /// <summary>The game doesn't say who pressed a hotbar, and nobody's favourites are read out to somebody else.</summary>
    public const string WhoseFavourites = "It can't be told whose favourites are meant. Pick the place in the generator's panel.";
    public static string Says(PlaceRow row, int number, int of) => $"Goal: {row.Name}{(row.Km is { } km ? $", {RoughKm.Text(km)}" : "")}. Favourite {number} of {of}.";
}
