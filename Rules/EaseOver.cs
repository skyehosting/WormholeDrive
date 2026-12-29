using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Who crosses over from one ship to another inside a tunnel is on another trip from that moment on, and what is drawn round them goes by that
/// one: a hair further along the way, and aside where the tunnel bends between the two. Nothing of it jumps: it goes on from how it was seen
/// last, and over a few seconds comes to be as the new trip has it. Too little of it at a time to be seen.
/// </summary>
public sealed class EaseOver
{
    /// <summary>How long that takes, in seconds.</summary>
    public const double Seconds = 4;
    /// <summary>No further than this, in radii: beyond it, it is another place altogether.</summary>
    private const double Most = 12;

    private double _on, _seen = double.NaN, _since = double.NegativeInfinity, _asideSince = double.NegativeInfinity;
    private Vector3D _aside;
    private Vector3D? _asideSeen;

    /// <summary>How far on the walls are to be drawn, in radii.</summary>
    /// <param name="here">How far along the way the player themself is by the trip they are on now, in radii.</param>
    /// <param name="passed">Seconds since the last frame.</param>
    /// <param name="changed">They have just changed over to it.</param>
    public double Along(double now, double passed, double here, bool changed)
    {
        if (changed)
        {
            double was = _seen + TunnelRoute.Speed * passed - here;
            (_on, _since) = (Math.Abs(was) < Most ? was : 0, now); // (NaN: nothing was seen before)
        }
        double on = _on * Rest(now - _since);
        _seen = here + on;
        return on;
    }

    /// <summary>How far aside the tunnel is to be drawn, in metres.</summary>
    /// <param name="here">Where its middle is by the trip they are on now, off the lane's line where the player themself is.</param>
    public Vector3D Aside(double now, Vector3D here, double radius, bool changed)
    {
        if (changed)
        {
            Vector3D was = _asideSeen is { } seen ? seen - here : default;
            (_aside, _asideSince) = (was.Length() < Most * radius ? was : default, now);
        }
        Vector3D aside = _aside * Rest(now - _asideSince);
        _asideSeen = here + aside;
        return aside;
    }

    /// <summary>A trip begins: nothing of the last one counts.</summary>
    public void Forget() => (_on, _seen, _aside, _asideSeen) = (0, double.NaN, default, null);

    private static double Rest(double since)
    {
        double k = Math.Clamp(since / Seconds, 0, 1);
        return 1 - k * k * (3 - 2 * k);
    }
}
