namespace WormholeDrive.Rules;

/// <summary>
/// How a ship flies that has to wait for its turn at the exit. It reaches the end of its way at the speed it comes out with; while it waits
/// it goes as fast as the others in the tunnel, or it would fall back onto them. It changes from one to the other and back gently:
/// whoever stands aboard is thrown across the deck by a leap in speed, and can be left behind.
/// </summary>
public sealed class ExitWait
{
    /// <summary>How long a change of speed takes, in seconds. (Not longer: it falls back towards those behind it all the while, see <see cref="Course.Join"/>.)</summary>
    public const double Change = 0.6;
    /// <summary>Whose turn it is at once is out within so many steps, and needn't change at all.</summary>
    public const int AtOnce = 3;

    private double _share = 1, _at = double.NaN;
    private int _steps;

    /// <summary>Once a step from the end of its way on.</summary>
    /// <param name="until">In how many seconds it is its turn, as far as that is known (<see cref="ExitQueue.Until"/>).</param>
    /// <returns>1: as fast as it comes out. 0: as fast as the others in the tunnel.</returns>
    public double Step(double now, double until)
    {
        double most = double.IsNaN(_at) ? 0 : Math.Clamp(now - _at, 0, 0.1) / Change;
        _at = now;
        if (++_steps > AtOnce)
            _share += Math.Clamp((until <= Change ? 1 : 0) - _share, -most, most);
        return _share;
    }
}
