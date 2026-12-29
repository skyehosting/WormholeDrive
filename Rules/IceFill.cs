namespace WormholeDrive.Rules;

/// <summary>
/// How much ice a drive that cools with it pulls into its own storage out of the containers joined to it. What its heat still takes, and no more: others live
/// off the same ice, such as a second drive, a gas generator or the ship it is docked to. All of that at once, for it is to last, also after its ship has
/// undocked. (A drive that isn't cooling is never asked: it pulls nothing.)
/// </summary>
public static class IceFill
{
    /// <summary>Kilograms that are worth a move: a handful at a time, not a crumb every frame.</summary>
    public const double Lot = 25;

    /// <summary>Seconds of an open gate's heat that count as still to come. It has no end; its opening asks for ten minutes of coolant as well.</summary>
    public const double GateAhead = 600;

    /// <summary>How much is taken out to melt next: a lot, or all that is still to be melted if that is less.</summary>
    /// <param name="now">What has to be melted this very moment.</param>
    /// <param name="heat">What the drive's heat still takes, as far as can be seen.</param>
    public static double Next(double now, double heat) => Math.Ceiling(Math.Max(now, Math.Min(heat, Lot)));

    /// <summary>How much of it belongs into the storage now.</summary>
    /// <param name="most">What fits into it in all.</param>
    /// <param name="heat">What the drive's heat still takes, as far as can be seen.</param>
    public static double Wanted(double most, double heat) => Math.Min(most, Math.Ceiling(Math.Max(0, heat)));

    /// <summary>Whether it is to be filled up: a lot is missing, or it can't give what is melted next.</summary>
    /// <param name="holds">What is in the storage.</param>
    public static bool Due(double holds, double wanted, double next) => holds < wanted && (wanted - holds >= Lot || holds < next);
}
