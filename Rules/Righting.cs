using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// How a ship that went in askew is brought straight in the tunnel, with all that is docked to it: which way it ends up, when that begins and how long it
/// takes. The tunnel turns it, not its gyros, so it makes no difference how heavy they are together or where the weight is.
/// </summary>
/// <param name="Entered">How the leading ship was turned as it went in.</param>
/// <param name="Straight">How it is turned at the end of that.</param>
/// <param name="From">When it begins, in seconds of the trip.</param>
/// <param name="Seconds">How long it takes.</param>
public readonly record struct Righting(Quaternion Entered, Quaternion Straight, double From, double Seconds)
{
    /// <summary>It never takes less, unless the trip is over sooner; a long way round takes longer, at so many degrees a second; and faster than <see cref="Most"/> it isn't done.</summary>
    private const double Least = 8, Gentle = 12, Most = 20;

    /// <param name="way">The tunnel: its forward is the way of travel.</param>
    /// <param name="seat">The seat it is flown from, against the leading ship (wherever among those docked together it is). Null: nobody could fly it.</param>
    /// <param name="until">When it has to be straight, in seconds of the trip.</param>
    /// <param name="width">How wide everything together is once the leading ship is turned so.</param>
    /// <param name="open">How wide the openings are.</param>
    public static Righting Plan(Quaternion entered, Quaternion way, Quaternion? seat, double from, double until, Func<Quaternion, double> width, double open)
    {
        double time = Math.Max(2, until - from);
        Quaternion straight = Straighten.Target(entered, way);
        // Nose first, however far that is. Only where there is no time for it, or it wouldn't fit out of the exit like that, by the nearest side.
        if (seat is { } helm)
        {
            Quaternion ahead = Straighten.NoseFirst(entered, way, Quaternion.Normalize(entered * helm));
            if (Degrees(entered, ahead) <= Most * time && (width(ahead) is var wide && wide <= open || wide <= width(straight)))
                straight = ahead;
        }
        return new(entered, straight, from, Math.Min(time, Math.Max(Least, Degrees(entered, straight) / Gentle)));
    }

    /// <summary>One that stays as it is.</summary>
    public static Righting None(Quaternion turned) => new(turned, turned, 0, Least);

    /// <summary>How it is turned at a moment of the trip.</summary>
    public Quaternion At(double t)
    {
        double k = Math.Clamp((t - From) / Seconds, 0, 1);
        return Quaternion.Slerp(Entered, Straight, (float)(k * k * (3 - 2 * k)));
    }

    /// <summary>How far round that is.</summary>
    public double Angle => Degrees(Entered, Straight);

    /// <summary>The room it needs until it is straight: its hull (<see cref="Bubble.Round"/>) as it came in, as it ends up, and every so often in between.</summary>
    public IEnumerable<(Vector3D At, double Half)> Swept(IReadOnlyList<(Vector3D At, double Half)> hull, Quaternion way)
    {
        int steps = Angle < 3 ? 0 : (int)Math.Ceiling(Angle / 30);
        foreach (var box in hull)
            yield return box;
        for (int i = 1; i <= steps; i++)
        {
            Quaternion turn = Straighten.Turn(Entered, Quaternion.Slerp(Entered, Straight, i / (float)steps)), seen = Quaternion.Normalize(Quaternion.Inverse(way) * turn * way);
            foreach ((Vector3D at, double half) in hull)
            {
                Vector3D to = Vector3D.Transform(new Vector3D(at.X, at.Y, -at.Z), seen); // (there, ahead is above 0)
                yield return (new Vector3D(to.X, to.Y, -to.Z), half);
            }
        }
    }

    private static double Degrees(Quaternion from, Quaternion to) => 2 * Math.Acos(Math.Min(1, Math.Abs(Quaternion.Dot(from, to)))) * 180 / Math.PI;
}
