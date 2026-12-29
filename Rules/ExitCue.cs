namespace WormholeDrive.Rules;

/// <summary>
/// When the far end of a ship's wormhole opens: not together with the near one, but as the first ship in the tunnel nears it, in
/// time to have formed and stood steady for a moment before the ship comes out. So an exit tears open with nothing in sight of it,
/// and a ship follows; and one that nobody goes through never opens at all. Where a trip is too short for that, the exit begins as
/// the ship begins to go in, and the first one through stays in the tunnel those few seconds longer that it needs.
/// </summary>
/// <param name="openingSeconds">How long a mouth takes to form.</param>
/// <param name="spareSeconds">How long it has to have stood steady.</param>
public readonly struct ExitCue(double openingSeconds, double spareSeconds)
{
    /// <summary>This long before a ship comes out, its exit begins to open.</summary>
    public double Lead { get; } = Math.Max(0, openingSeconds) + Math.Max(0, spareSeconds);

    /// <summary>Whether it is time, for a ship that has this long to go.</summary>
    public bool Due(double remaining) => remaining <= Lead;

    /// <summary>Whether a trip this long is too short for the exit to wait until the ship is in the tunnel.</summary>
    public bool AtOnce(double tripSeconds) => tripSeconds < Lead;

    /// <summary>The least time a ship has to be in the tunnel, for its exit to be ready.</summary>
    /// <param name="exitAge">How long ago the exit began to open; below 0 if it hasn't.</param>
    public double Least(double exitAge) => Math.Max(0, Lead - Math.Max(0, exitAge));

    /// <summary>How long a ship is in the tunnel: its trip, or longer where its exit isn't ready by then.</summary>
    public double Inside(double tripSeconds, double exitAge) => Math.Max(tripSeconds, Least(exitAge));
}
