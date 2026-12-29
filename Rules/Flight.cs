namespace WormholeDrive.Rules;

/// <summary>
/// Where the two ends of the tunnel are, seen from a ship at rest in its lane, all along one trip. The entrance falls away
/// behind it, slowly at first and then faster and faster; the exit comes up ahead the same way run backwards, so both are
/// passed at the speed the ship really goes in and out at. The preview's Follow trip moves the same way.
/// Lengths in metres along the way the ship travels, 0 at the middle of the ship; ahead is positive.
/// </summary>
public sealed class Flight
{
    /// <summary>An end this many radii away no longer shows or straightens the tunnel.</summary>
    public const double Sight = 100;
    /// <summary>Closer than this (in radii) an end is drawn from where it exactly is.</summary>
    private const double Near = 24;
    private const double GentlePull = 0.2;   // radii a second, cubed: how the preview's ends fall away

    private readonly double _in, _out, _pull, _speedIn, _speedOut, _radius;

    public double Seconds { get; }

    /// <param name="depthIn">How far the middle of the ship was through the entrance when it was taken in.</param>
    /// <param name="aheadOut">How far ahead of the middle of the ship the exit is when it is let out; below 0 when it is put wholly in front of it.</param>
    public Flight(double seconds, double radius, double depthIn, double aheadOut, double speedIn, double speedOut)
    {
        Seconds = Math.Max(0.5, Finite(seconds, 10));
        _radius = Math.Max(1, Finite(radius, 60));
        _in = Finite(depthIn, 0);
        _out = Finite(aheadOut, 0);
        _speedIn = Math.Max(1, Finite(speedIn, 10));
        _speedOut = Math.Max(1, Finite(speedOut, 10));
        double half = Seconds / 2;
        _pull = Math.Max(GentlePull, Sight / (half * half * half)); // each end has its half of the trip to itself
    }

    public double Entrance(double t) => -_in - Fall(t, _speedIn);
    public double Exit(double t) => _out + Fall(Seconds - t, _speedOut);

    private double Fall(double t, double speed)
    {
        t = Math.Max(0, t);
        return speed * t + _pull * t * t * t * _radius;
    }

    /// <summary>
    /// What to draw now. The gas in the tunnel must stand still against an end as the eye goes through it, or it would jump:
    /// <paramref name="crossedAt"/> is when the eye passed the entrance, 0 if it was through before the ship was taken in.
    /// </summary>
    public TunnelShape At(double t, double crossedAt, double radiusNow)
    {
        double shift = Shift(t, crossedAt);
        bool front = t > Seconds / 2;
        double end = front ? Exit(t) : Entrance(t);
        double held = (end + shift) / radiusNow;
        return Math.Abs(end) / radiusNow < Near && Math.Abs(held) < Sight
            ? new TunnelShape(front ? TunnelAnchor.Exit : TunnelAnchor.Entrance, end, held)
            : new TunnelShape(front ? TunnelAnchor.ShipExitAhead : TunnelAnchor.ShipEntranceBehind, -shift, held);
    }

    private double Shift(double t, double crossedAt)
    {
        double passed = Math.Clamp(crossedAt, 0, Seconds / 2), begins = Math.Max(0.2 * Seconds, passed);
        double from = -Entrance(passed), to = -_out;
        double k = Math.Clamp((t - begins) / (0.8 * Seconds - begins), 0, 1);
        return from + (to - from) * k * k * (3 - 2 * k);
    }

    private static double Finite(double value, double otherwise) => double.IsFinite(value) ? value : otherwise;
}

/// <summary>What the tunnel's mesh stands on (WormholePixel.hlsl reads these numbers).</summary>
public enum TunnelAnchor { Entrance = 0, ShipEntranceBehind = 1, Exit = 2, ShipExitAhead = 3 }

/// <param name="Along">Where the mesh stands, in metres along the way of travel from the middle of the ship.</param>
/// <param name="Held">Where that end is in the gas of the tunnel, in radii: below 0 behind, above 0 ahead.</param>
public readonly record struct TunnelShape(TunnelAnchor Anchor, double Along, double Held)
{
    /// <summary>
    /// Where the gas of the tunnel begins to count, in metres along from the middle of the ship: what the shader tells everything in
    /// the tunnel by, its bridges too. That is where the mesh stands only while it goes with the ship; on an end it is
    /// <see cref="Held"/> away from it.
    /// </summary>
    public double Origin(double radius) => OnEnd ? Along - Held * radius : Along;

    /// <summary>The mesh stands on the end itself; else it goes with the ship.</summary>
    public bool OnEnd => Anchor is TunnelAnchor.Entrance or TunnelAnchor.Exit;
}
