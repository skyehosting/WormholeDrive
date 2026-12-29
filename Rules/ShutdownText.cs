namespace WormholeDrive.Rules;

/// <summary>Who was in a tunnel as it was shut.</summary>
/// <param name="Ships">Dropped out on the way.</param>
/// <param name="Alone">People without a ship who did.</param>
/// <param name="Arriving">So near the end that they come out there.</param>
public readonly record struct ShutCount(int Ships, int Alone, int Arriving = 0)
{
    public bool Nobody => Ships + Alone + Arriving == 0;
}

/// <summary>What everybody reads when a tunnel is shut.</summary>
public static class ShutdownText
{
    public const string Nothing = "There is no tunnel to shut down.";
    public const string NotAllowed = "This server doesn't let a tunnel be shut down.";
    public const string NotThrough = "The tunnel was shut down. Your ship was not through yet and stays here.";
    public const string NotThroughCollapsed = "The wormhole collapsed. Your ship was not through yet and stays here.";
    public const string ClosedOnly = "Closed. Those inside arrive. Only the owner or their faction can drop them out.";

    /// <summary>"518 km", "4.2 km".</summary>
    public static string Km(double kilometres) => kilometres < 9.95 ? $"{Math.Max(0, kilometres):0.0} km" : $"{kilometres:N0} km";

    /// <summary>For everybody aboard a ship that dropped out: why, and where they are.</summary>
    /// <param name="why">One of <see cref="DropWhy"/>.</param>
    /// <param name="toExit">Kilometres to the exit they were bound for; null in the dark passage, which doesn't say where it ends.</param>
    /// <param name="away">They were out of the game as it happened, and read it as they come back.</param>
    public static string Out(string? why, double toEntrance, double? toExit, bool away)
    {
        string what = why switch { DropWhy.Switch => "The generator was switched off.", DropWhy.Collapse => "The wormhole collapsed.", _ => "The tunnel was shut down." };
        if (away)
            return $"While you were away: {char.ToLowerInvariant(what[0])}{what[1..]} You came out {Km(toEntrance)} from the entrance.";
        return toExit is { } left && toEntrance + left > 0
            ? $"{what} You are out {100 * toEntrance / (toEntrance + left):0}% of the way: {Km(toEntrance)} from the entrance, {Km(left)} from the exit."
            : $"{what} You are out, {Km(toEntrance)} from the entrance.";
    }

    /// <summary>In the tunnel, for the crew of the drive that opened it.</summary>
    public const string CrewInside = "Switching the generator off now drops everybody out.";

    /// <summary>"3 ships and 1 person".</summary>
    public static string Who(int ships, int alone) => (ships, alone) switch
    {
        (_, 0) => Ships(ships),
        (0, _) => People(alone),
        _ => $"{Ships(ships)} and {People(alone)}",
    };

    private static string Ships(int n) => n == 1 ? "1 ship" : $"{n} ships";
    private static string People(int n) => n == 1 ? "1 person" : $"{n} people";

    /// <summary>What became of those inside, in one sentence.</summary>
    public static string Fate(ShutCount who) =>
        who.Ships + who.Alone > 0 ? $"{Who(who.Ships, who.Alone)} dropped out on the way."
        : who.Arriving > 0 ? "Those inside were all but there, and arrive."
        : "Nobody was inside.";

    /// <summary>For the drive's crew.</summary>
    public static string Crew(Press press, ShutCount who) => $"{(press == Press.Switch ? "The generator was switched off." : "Tunnel shut down.")} {Fate(who)}";

    /// <summary>For the drive's crew, where whoever pressed may only close it.</summary>
    public static string CrewClosed(Press press) => press == Press.Switch ? "The generator was switched off. Its wormhole closes, and those inside arrive." : ClosedOnly;

    /// <summary>For the drive's crew, where nothing was open yet: its way was still being plotted, or it waited to build itself again.</summary>
    public static string CrewCalledOff(Press press) => $"{(press == Press.Switch ? "The generator was switched off." : "Called off.")} Its wormhole doesn't open any more.";

    /// <summary>For the station at a gate's other end.</summary>
    public static string OtherEnd(string station, bool dropped, ShutCount who) => dropped ? $"{station} has shut the gate down. {Fate(who)}" : $"{station} has closed the gate. Those inside arrive.";

    /// <summary>One line of the panel: who is in the tunnel.</summary>
    public static string Inside(bool open, int ships, int alone) =>
        ships + alone == 0 ? open ? "Wormhole open." : "" : open ? $"Wormhole open. {Who(ships, alone)} inside." : $"Its wormhole has closed. {Who(ships, alone)} still on the way.";
}
