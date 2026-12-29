using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// The ball of a station machine in its three rings: the outer one turns on the frame, each of the others on the one round it, and the ball by
/// itself round its spindle. Slowly while the machine waits, fast while it holds a gate open, and it takes its time to get there. It begins as
/// the game hangs the parts (tools/content/drives/gimbal.py).
/// </summary>
/// <param name="outer">How the rings and the ball are hung on the block. A ring's own x is its axle, the ball's own y its spindle.</param>
public sealed class Gimbal(Quaternion outer, Quaternion middle, Quaternion inner, Quaternion ball)
{
    /// <summary>How fast the outer ring turns, in degrees a second; how much faster it gets in each, and slower.</summary>
    public const double Waiting = 9, Recharging = 26, Working = 115, Gains = 38, Loses = 18;
    /// <summary>How much faster the rings go under full pressure (<see cref="CorePressure"/>): it is they that hold it.</summary>
    public const double Pressed = 0.6;
    /// <summary>How far each cap comes off the ball while it works, in metres, and how many seconds that takes.</summary>
    public const double Apart = 0.10, Opens = 2;
    private const double RingOfRing = 1.31, RingOfRingOfRing = 1.73, OfBall = 2.2; // as fast as the outer one: never the same picture twice

    private readonly double[] _turned = new double[4];
    private double _speed, _open, _last = double.NaN;

    /// <summary>Nothing moves.</summary>
    public bool Still => _speed <= 0 && _open <= 0;

    /// <param name="pressure">How hard the wormhole in the ball presses.</param>
    public void Move(Lamp now, double seconds, double pressure = 0)
    {
        double step = double.IsNaN(_last) ? 0 : Math.Clamp(seconds - _last, 0, 0.25); // (a long picture must not throw it round)
        _last = seconds;
        _speed = Towards(_speed, now switch { Lamp.Active => Working * (1 + Pressed * pressure), Lamp.Recharging => Recharging, Lamp.Ready => Waiting, _ => 0 }, Gains * step, Loses * step);
        _open = Towards(_open, now == Lamp.Active ? 1 : 0, step / Opens, step / Opens);
        double[] rates = [1, RingOfRing, RingOfRingOfRing, OfBall];
        for (int i = 0; i < rates.Length; i++)
            _turned[i] = (_turned[i] + _speed * rates[i] * step) % 360;
    }

    /// <summary>Where a part is now.</summary>
    /// <param name="hung">Where the game has hung it, and <paramref name="lies"/> how.</param>
    public (Vector3 At, Quaternion Lies) Stand(GimbalPart part, Vector3 hung, Quaternion lies)
    {
        if (part is GimbalPart.Cap or GimbalPart.Ball)
        {
            Quaternion spun = Turned(ball * Vector3.UnitY, _turned[3]) * lies;
            return (part == GimbalPart.Cap ? hung + spun * Vector3.UnitY * (float)(Apart * _open * _open * (3 - 2 * _open)) : hung, spun);
        }
        Quaternion now = outer * Axle(0);
        if (part != GimbalPart.Outer)
            now = now * Quaternion.Inverse(outer) * middle * Axle(1);
        if (part == GimbalPart.Inner)
            now = now * Quaternion.Inverse(middle) * inner * Axle(2);
        return (hung, now);
    }

    private Quaternion Axle(int ring) => Turned(Vector3.UnitX, -_turned[ring]);

    private static Quaternion Turned(Vector3 round, double degrees) => Quaternion.CreateFromAxisAngle(round, (float)(degrees * Math.PI / 180));

    private static double Towards(double is_, double wanted, double up, double down) => is_ < wanted ? Math.Min(wanted, is_ + up) : Math.Max(wanted, is_ - down);
}
