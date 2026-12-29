namespace WormholeDrive.Tests;
/// <summary>The hulls used, by name.</summary>
static class Hulls
{
    private static readonly Dictionary<string, Hull> Made = [];
    private static readonly Dictionary<string, (double, double, double)> Sizes = new()
    {
        ["tiny"] = (5, 5, 10), ["narrow"] = (5, 5, 40), ["fighter"] = (10, 5, 15), ["hauler"] = (20, 12.5, 90), ["freighter"] = (30, 20, 150), ["carrier"] = (75, 50, 300), ["person"] = (1.25, 1.25, 1.25),
    };

    public static Hull Get(string name)
    {
        lock (Made)
        {
            if (!Made.TryGetValue(name, out Hull? hull))
                Made[name] = hull = Sizes[name] is var (x, y, z) ? new Hull(name, x, y, z) : null!;
            return hull;
        }
    }

    /// <summary>A pilot's eye: a little behind the bow. Counted from the middle.</summary>
    public static double Cockpit(Hull hull) => hull.HalfLength - Math.Min(6, 0.35 * hull.HalfLength);
    /// <summary>The view from outside, behind the ship.</summary>
    public static double Behind(Hull hull) => -hull.HalfLength - Math.Max(15, 0.6 * 2 * hull.HalfLength);
}
