using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// How a ship's picture is turned (<see cref="FlownShip"/>), told in the tunnel's own directions. The server turns a ship as it lets it out, and the player
/// may not know yet which way its opening faces: the picture isn't turned with it in that frame, but goes on as it was, and comes round softly
/// once the way is known.
/// </summary>
public sealed class Facing
{
    private const double Fastest = 45, Calm = 2; // degrees in a second; and so much of what is left in a second, near the end

    private Quaternion _now = Quaternion.Identity, _off = Quaternion.Identity;
    private Vector3D _way;

    /// <summary>It is turned as its ship is.</summary>
    public bool Straight => Angle(_off) < 0.5;

    /// <summary>It is drawn as it is.</summary>
    public void Is(in Way drawn, Quaternion ship) => (_now, _off, _way) = (Quaternion.Inverse(Flying.Frame(drawn.Axis)) * ship, Quaternion.Identity, default);

    /// <summary>A frame on.</summary>
    /// <param name="line">The line its ship flies along; null: none that is known.</param>
    /// <param name="moved">It, or the player's own ship, was moved in this frame.</param>
    public void Step(double dt, in Way drawn, Way? line, Quaternion ship, bool moved)
    {
        Quaternion its = Quaternion.Inverse(Flying.Frame(drawn.Axis)) * (line is { } l ? drawn.TurnFrom(l) * ship : ship);
        Vector3D way = line?.Axis ?? default;
        if (moved || (way - _way).LengthSquared() > 1e-4)
            _off = Quaternion.Normalize(_now * Quaternion.Inverse(its)); // (whatever has changed, it goes on as it was seen)
        _way = way;
        double left = Angle(_off), by = Math.Min(dt, 0.06) * Math.Clamp(Calm * left, 1, Fastest);
        if (line != null)
            _off = left <= by ? Quaternion.Identity : Quaternion.Normalize(Quaternion.Slerp(_off, Quaternion.Identity, (float)(by / left)));
        _now = Quaternion.Normalize(_off * its);
    }

    /// <summary>How it is turned in the world, in a tunnel drawn along this line.</summary>
    public Quaternion In(in Way drawn) => Quaternion.Normalize(Flying.Frame(drawn.Axis) * _now);

    /// <summary>In degrees.</summary>
    private static double Angle(Quaternion q) => 2 * Math.Atan2(Math.Sqrt((double)q.X * q.X + (double)q.Y * q.Y + (double)q.Z * q.Z), Math.Abs(q.W)) * 180 / Math.PI;
}
