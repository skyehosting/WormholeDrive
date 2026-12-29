namespace WormholeDrive.Rules;

/// <summary>
/// Distances as players are told them: whole kilometres up to a thousand, then to the next ten, hundred and so on. Told to the metre
/// from three places, they would give away where something is that somebody only heard of.
/// </summary>
public static class RoughKm
{
    public static double Of(double kilometres) => Step(kilometres) is var step ? Math.Round(kilometres / step) * step : 0;

    /// <summary>Never less than it is: what power, heat and time are worked out from.</summary>
    public static double Up(double kilometres) => Step(kilometres) is var step ? Math.Ceiling(kilometres / step - 1e-9) * step : 0;

    public static string Text(double kilometres) => $"{Of(kilometres):N0} km";

    private static double Step(double kilometres)
    {
        double step = 1;
        while (kilometres / step >= 1000 && step < 1e9)
            step *= 10;
        return step;
    }
}
