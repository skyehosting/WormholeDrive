namespace WormholeDrive.Rules;

/// <summary>What the panel says of a drive that is switched off.</summary>
public static class OffLine
{
    /// <param name="running">Degrees a second that its wormhole, still open, goes on adding; 0 with none.</param>
    /// <param name="restsBy">Degrees a second it loses at rest.</param>
    public static string Of(HeatState heat, double running, double restsBy) =>
        running > 0 ? $"Switched off. Its wormhole still stands and heats the core: {heat.Degrees:N0}°, {running:0.0}° more a second."
        : heat is { Hot: true, Resting: true } ? $"Switched off. The core rests: {heat.Degrees:N0}°, cold in about {About(heat.Degrees / restsBy)}. No coolant is used."
        : "Switched off.";

    /// <summary>A while, to read: "45 s", "5 min 25 s". By fives from a minute on, so that it doesn't flicker.</summary>
    private static string About(double seconds)
    {
        if (seconds < 60)
            return $"{Math.Ceiling(seconds):0} s";
        int rounded = 5 * (int)Math.Round(seconds / 5);
        return rounded % 60 == 0 ? $"{rounded / 60} min" : $"{rounded / 60} min {rounded % 60} s";
    }
}
