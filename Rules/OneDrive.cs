namespace WormholeDrive.Rules;

/// <summary>A ship has one wormhole drive that works, however many are built into it.</summary>
public static class OneDrive
{
    /// <param name="Busy">It has a wormhole open or on the way, or its core is hot or recharging: whatever else there is has to wait.</param>
    /// <param name="Stored">Its charge.</param>
    /// <param name="Fits">The whole ship, with what is docked to it, goes through a wormhole of its class.</param>
    /// <param name="Km">Its reach.</param>
    public readonly record struct Candidate(string Id, bool Working, bool Busy, double Stored, bool Fits = true, double Km = 0);

    /// <summary>
    /// The one that counts: a busy one first, then one the ship fits through, then the one that reaches the furthest, so a docked craft's
    /// small drive never pushes the ship's own aside. Among equals the one that has charged the most, so no second one ever starts to.
    /// </summary>
    public static string? Active(IReadOnlyCollection<Candidate> drives) =>
        drives.Where(d => d.Working || d.Busy)
            .OrderByDescending(d => d.Busy).ThenByDescending(d => d.Fits).ThenByDescending(d => d.Km).ThenByDescending(d => d.Stored).ThenBy(d => d.Id, StringComparer.Ordinal).Select(d => d.Id).FirstOrDefault();
}
