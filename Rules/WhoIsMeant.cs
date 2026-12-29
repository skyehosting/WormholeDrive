namespace WormholeDrive.Rules;

/// <summary>Finds the player somebody means by a name they typed: the whole of it, or as much as only one of them begins with.</summary>
public static class WhoIsMeant
{
    /// <returns>The one; or null, and <paramref name="several"/> has those it could be.</returns>
    public static T? Find<T>(string? typed, IReadOnlyCollection<T> people, Func<T, string> name, out IReadOnlyList<T> several) where T : class
    {
        string wanted = PlaceBook.Clean(typed);
        several = [];
        if (wanted.Length == 0)
            return null;
        foreach (Func<string, bool> fits in new Func<string, bool>[]
        {
            n => string.Equals(n, wanted, StringComparison.Ordinal), n => string.Equals(n, wanted, StringComparison.OrdinalIgnoreCase),
            n => n.StartsWith(wanted, StringComparison.OrdinalIgnoreCase), n => n.Contains(wanted, StringComparison.OrdinalIgnoreCase),
        })
        {
            List<T> found = people.Where(p => fits(PlaceBook.Clean(name(p)))).ToList();
            if (found.Count == 1)
                return found[0];
            several = found;
            if (found.Count > 1)
                return null;
        }
        return null;
    }
}
