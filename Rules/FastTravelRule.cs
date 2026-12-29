namespace WormholeDrive.Rules;

/// <summary>
/// Which of the game's own fast travel is turned off (ReplaceFastTravel). While the server stands gates between NPC stations, only where one
/// does what fast travel did: some stations have none, such as those that aren't in a neighbouring sector, or whose gate would stand in
/// gravity, and nobody could get there quickly any more. Without those gates all of it is off, as ever.
/// </summary>
public static class FastTravelRule
{
    /// <param name="replace">The server's ReplaceFastTravel.</param>
    /// <param name="gated">The links that have a gate; null while there is no network of gates, or it isn't known yet.</param>
    /// <param name="from">The station the player is at; null if it can't be told.</param>
    public static bool Refused(bool replace, IReadOnlyCollection<GateLink>? gated, string? from, string? to) =>
        replace && (gated == null || from == null || to == null || gated.Any(l => l.Joins(from, to)));
}
