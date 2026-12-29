namespace WormholeDrive.Rules;

/// <summary>
/// Finds what a saved block kept in the parts of its successor. The game keeps a block's data part by part, each under the part's own ID, and
/// drops what is under an ID the block no longer has: the settings of a generator would be gone with it.
/// </summary>
public static class PartMatch
{
    /// <summary>
    /// The saved parts under the IDs of the successor. A part goes by its ID; if the successor has none of that ID, by the kind of data in it,
    /// where both have just one of that kind left. What can't be told apart keeps its ID, and the game deals with it.
    /// </summary>
    public static Guid[] Renamed<TKind>(IReadOnlyList<(Guid Id, TKind? Kind)> saved, IReadOnlyList<(Guid Id, TKind? Kind)> now) where TKind : class
    {
        var had = saved.Select(p => p.Id).ToHashSet();
        var has = now.Select(p => p.Id).ToHashSet();
        var left = now.Where(p => p.Kind != null && !had.Contains(p.Id)).ToLookup(p => p.Kind!, p => p.Id);
        var lost = saved.Where(p => p.Kind != null && !has.Contains(p.Id)).ToLookup(p => p.Kind!);
        return [.. saved.Select(p => p.Kind != null && !has.Contains(p.Id) && lost[p.Kind].Count() == 1 && left[p.Kind].Count() == 1 ? left[p.Kind].Single() : p.Id)];
    }

    /// <summary>Where each part that is wanted stands among the saved ones, -1 for one that isn't there or holds another kind of data.</summary>
    public static int[] Places<TKind>(IReadOnlyList<(Guid Id, TKind? Kind)> saved, IReadOnlyList<(Guid Id, TKind? Kind)> wanted) where TKind : class
    {
        int[] places = new int[wanted.Count];
        for (int i = 0; i < places.Length; i++)
        {
            places[i] = -1;
            for (int j = 0; j < saved.Count && places[i] < 0; j++)
                if (saved[j].Id == wanted[i].Id && Equals(saved[j].Kind, wanted[i].Kind))
                    places[i] = j;
        }
        return places;
    }
}
