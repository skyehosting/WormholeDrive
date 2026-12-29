namespace WormholeDrive.Rules;

/// <summary>
/// Near a station a ship is slowed once it is out: at 250 m/s one is past it in four seconds. Not before its stern is clear, or it
/// would stand in the way of those behind it.
/// </summary>
public static class ArrivalSpeed
{
    /// <summary>In so many seconds.</summary>
    public const double Within = 3;

    /// <param name="from">As fast as it came out, in m/s.</param>
    /// <param name="to">What it is slowed to. 0: it isn't.</param>
    /// <param name="since">Seconds since its stern was clear.</param>
    public static double At(double from, double to, double since)
    {
        if (to <= 0 || from <= to || since <= 0)
            return from;
        double k = Math.Min(1, since / Within);
        return from + (to - from) * k * k * (3 - 2 * k);
    }
}
