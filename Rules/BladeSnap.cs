namespace WormholeDrive.Rules;

/// <summary>
/// The Military drive's blast blades: when its state changes they snap shut over the mirror, its lights change behind them, and they open again.
/// While nothing changes they stand open.
/// </summary>
public sealed class BladeSnap
{
    /// <summary>In seconds: until they are shut, how long they stay so, until they are open again.</summary>
    public const double Closes = 0.5, Stays = 0.2, Opens = 0.6;
    /// <summary>How far a blade turns round its pivot: just so many degrees that every tip comes to the middle (military_moving.py: BLADE_SHUT).</summary>
    public const double Degrees = 49.51139;

    private double _began = double.NegativeInfinity;
    private bool _changing;

    /// <summary>What the lights show meanwhile.</summary>
    public Lamp Shown { get; private set; }

    public BladeSnap(Lamp now) => Shown = now;

    /// <summary>How far they are shut at this moment, 0 to 1. <paramref name="told"/>: what the drive does now. A change while they already open again gets a snap of its own.</summary>
    public double Move(Lamp told, double now)
    {
        if (now - _began >= Closes + Stays + Opens && !_changing)
        {
            if (told == Shown)
                return 0;
            (_began, _changing) = (now, true);
        }
        double since = now - _began;
        if (since < Closes)
            return Ease(since / Closes);
        if (_changing || since < Closes + Stays)
            Shown = told; // (also when the pictures come so slowly that nobody saw them shut)
        _changing = false;
        return 1 - Ease(Math.Clamp((since - Closes - Stays) / Opens, 0, 1));
    }

    private static double Ease(double x) => x * x * (3 - 2 * x);
}
