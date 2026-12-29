using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// How hard the wormhole in the ball of a station machine presses against what holds it, about 0 to 1. While a gate is open it presses a little and is
/// never quite still. A ship that goes through swells it, and it swings back and forth a few times before it has settled again, like anything heavy on springs.
/// </summary>
public sealed class CorePressure
{
    /// <summary>With a gate open and nobody in it, and with a ship on its way through. How often it swings in a second, and how fast that dies away (1: at once).</summary>
    public const double Resting = 0.16, Passing = 1, Swings = 0.42, Dies = 0.24;
    /// <summary>It never presses harder than this, however it swings.</summary>
    public const double Most = 1.3;
    /// <summary>Metres: a gate stands no further than this from the machine that holds it open.</summary>
    public const double Farthest = 1500;
    private const double Step = 0.01, Pause = 1; // seconds: how finely it is worked out, and after how long unseen it starts from rest

    private double _speed, _last = double.NaN;

    public double Now { get; private set; }

    public void Move(Lamp lamp, bool passing, double seconds)
    {
        double wanted = lamp != Lamp.Active ? 0 : passing ? Passing + 0.10 * Math.Sin(2 * Math.PI * 0.9 * seconds) : Resting * (1 + 0.35 * Math.Sin(2 * Math.PI * 0.11 * seconds) + 0.2 * Math.Sin(2 * Math.PI * 0.27 * seconds));
        double since = seconds - _last;
        _last = seconds;
        if (!(since >= 0 && since <= Pause))
        {
            (Now, _speed) = (wanted, 0);
            return;
        }
        const double pull = 2 * Math.PI * Swings;
        for (double left = since; left > 0; left -= Step)
        {
            double step = Math.Min(Step, left);
            _speed += (pull * pull * (wanted - Now) - 2 * Dies * pull * _speed) * step;
            Now = Math.Clamp(Now + _speed * step, 0, Most);
            if (Now <= 0 && _speed < 0)
                _speed = 0;
        }
    }

    /// <summary>Which machine holds the gate at a place open: the nearest. Null if none is near.</summary>
    /// <param name="cores">Where each machine stands that holds one open.</param>
    public static int? Behind(Vector3D gate, IReadOnlyList<Vector3D> cores)
    {
        int? nearest = null;
        double least = Farthest * Farthest;
        for (int i = 0; i < cores.Count; i++)
            if ((cores[i] - gate).LengthSquared() is var far && far <= least)
                (nearest, least) = (i, far);
        return nearest;
    }
}
