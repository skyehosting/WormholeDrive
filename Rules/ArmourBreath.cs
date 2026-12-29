namespace WormholeDrive.Rules;

/// <summary>
/// The living armour of a Prototech drive: while the drive holds a wormhole its plates stand open, else they lie on it and breathe, a wave of
/// a few centimetres that runs from its eye to its tail. Without power they lie still.
/// </summary>
public sealed class ArmourBreath
{
    /// <summary>In seconds: how long the plates take to open or shut, and one breath.</summary>
    public const double Takes = 1, Breath = 4;

    private double _open, _awake, _last = double.NaN;

    /// <summary>All of them are shut and still.</summary>
    public bool Still => _open <= 0 && _awake <= 0;

    public void Move(Lamp now, double seconds)
    {
        double step = double.IsNaN(_last) ? 0 : Math.Clamp((seconds - _last) / Takes, 0, 1);
        _last = seconds;
        _open = Towards(_open, now == Lamp.Active ? 1 : 0, step);
        _awake = Towards(_awake, now == Lamp.Off ? 0 : 1, step);
    }

    /// <summary>How far a plate is open, 0 to 1.</summary>
    /// <param name="along">Where it is on the drive: 0 at its front, 1 at its back.</param>
    public double Open(double along)
    {
        double wave = 0.5 + 0.5 * Math.Cos(2 * Math.PI * ((double.IsNaN(_last) ? 0 : _last) / Breath % 1 - 0.75 * along)), open = Ease(_open);
        wave *= wave;
        return open * (0.90 + 0.10 * wave) + (1 - open) * 0.13 * wave * Ease(_awake);
    }

    private static double Towards(double is_, double wanted, double step) => is_ < wanted ? Math.Min(wanted, is_ + step) : Math.Max(wanted, is_ - step);

    private static double Ease(double x) => x * x * (3 - 2 * x);
}
