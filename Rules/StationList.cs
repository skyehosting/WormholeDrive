namespace WormholeDrive.Rules;

/// <summary>
/// The stations a drive's panel lists while it is open. The game knows the picked line by its place alone: when the list has changed, it
/// sets whatever stands there now. So the lines up to the picked one keep their places, also when their stations are gone, and the
/// others come after them.
/// </summary>
public static class StationList
{
    private const int Longest = 200;

    /// <summary>Whether a pick a player's game sends is taken: anything of a sensible length (it goes into everybody's list, listed or not), and whatever is listed.</summary>
    public static bool Takes(string? picked, IReadOnlyCollection<string> listed) => picked == null || picked.Length <= Longest || listed.Contains(picked);

    /// <param name="listed">What the panel lists now.</param>
    /// <param name="picked">The one the player picked, if any: it is always in the list.</param>
    /// <param name="reachable">The stations there are, nearest first.</param>
    public static string[] Next(IReadOnlyCollection<string> listed, string? picked, IEnumerable<string> reachable)
    {
        if (picked == null)
            return reachable.Distinct().ToArray();
        IEnumerable<string> held = listed.Contains(picked) ? listed.TakeWhile(name => name != picked).Append(picked) : []; // (not yet: just opened)
        return held.Concat(reachable).Append(picked).Distinct().ToArray();
    }
}
