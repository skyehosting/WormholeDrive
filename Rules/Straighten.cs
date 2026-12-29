using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// How a ship that went in at an angle is brought straight in the tunnel: its pilot comes to look exactly the way it travels, by the shortest
/// turn there is. Where nobody could fly it, the side of it does that points most nearly that way; which side that is has nothing to do with
/// how its grid was first laid down. It is never rolled: whoever flew in upside down, or on their side, flies on so and comes out so. What is
/// up is each crew's own, and there is no other in a tunnel. When that is done, and how fast: <see cref="Righting"/>.
/// </summary>
public static class Straighten
{
    private static readonly Vector3[] Sides = [Vector3.Forward, Vector3.Backward, Vector3.Left, Vector3.Right, Vector3.Up, Vector3.Down];

    /// <summary>How the ship is to be turned, by the side of it that is nearest.</summary>
    /// <param name="entered">How its grid was turned as it went in.</param>
    /// <param name="way">The tunnel: its forward is the way of travel.</param>
    public static Quaternion Target(Quaternion entered, Quaternion way)
    {
        Vector3 travel = Vector3.Transform(Vector3.Forward, way);
        Vector3 ahead = Sides.Select(s => Vector3.Transform(s, entered)).MaxBy(s => Vector3.Dot(s, travel));
        return Quaternion.Normalize(Between(ahead, travel) * entered);
    }

    /// <summary>How the ship is to be turned so that its pilot looks ahead.</summary>
    /// <param name="seat">How the seat it is flown from was turned as it went in, in the world.</param>
    public static Quaternion NoseFirst(Quaternion entered, Quaternion way, Quaternion seat)
    {
        Vector3 travel = Vector3.Transform(Vector3.Forward, way), look = Vector3.Transform(Vector3.Forward, seat), up = Vector3.Transform(Vector3.Up, seat);
        // Tail first, or nearly: the shortest turn may lead over the top there, and end upside down. Round it goes instead, with what is up for them kept up.
        Vector3 level = up - travel * Vector3.Dot(up, travel);
        if (Vector3.Dot(look, travel) < 0 && level.Length() > 0.3f)
            return Quaternion.Normalize(Quaternion.CreateFromForwardUp(travel, Vector3.Normalize(level)) * Quaternion.Inverse(seat) * entered);
        return Quaternion.Normalize(Between(look, travel) * entered);
    }

    /// <summary>By how many degrees somebody in a seat turned so looks past the way of travel.</summary>
    public static double Past(Quaternion seat, Quaternion way) =>
        Math.Acos(Math.Clamp(Vector3.Dot(Vector3.Transform(Vector3.Forward, seat), Vector3.Transform(Vector3.Forward, way)), -1, 1)) * 180 / Math.PI;

    /// <summary>The shortest turn from one direction to another that isn't its opposite.</summary>
    private static Quaternion Between(Vector3 from, Vector3 to)
    {
        Vector3 axis = Vector3.Cross(from, to);
        return Quaternion.Normalize(new Quaternion(axis.X, axis.Y, axis.Z, 1 + Vector3.Dot(from, to)));
    }

    /// <summary>The turn from how it went in to how it ends up.</summary>
    public static Quaternion Turn(Quaternion entered, Quaternion target) => Quaternion.Normalize(target * Quaternion.Inverse(entered));
}
