using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>The sums of flying a ship along its course.</summary>
public static class Flying
{
    /// <summary>The directions of a tunnel, the same for every ship in it: the way of travel is its forward.</summary>
    public static Quaternion Frame(Vector3D axis)
    {
        Vector3 forward = Vector3.Normalize((Vector3)axis);
        return Quaternion.CreateFromForwardUp(forward, MathF.Abs(forward.Y) < 0.9f ? Vector3.Up : Vector3.Right);
    }

    /// <summary>
    /// How a ship is turned as it leaves a tunnel whose exit faces another way than its entrance did: as the tunnel itself is,
    /// so against the ring, the clouds and its own tunnel it stands exactly as it did.
    /// </summary>
    /// <param name="turned">How it, or anything that goes with it, was turned in the tunnel.</param>
    public static Quaternion Out(Vector3D entered, Vector3D leaves, Quaternion turned) =>
        Quaternion.Normalize(Frame(leaves) * Quaternion.Inverse(Frame(entered)) * turned);

    /// <summary>
    /// Whether a ship is turned as it leaves (<see cref="Out"/>): not where its exit faces all but the way it went in. The server
    /// goes by this as it lets a ship out, and so does the sky the players' games draw in the exit before that (<see cref="FarSky"/>).
    /// </summary>
    public static bool Turns(Vector3D entered, Vector3D leaves) => Vector3D.Dot(Vector3D.Normalize(entered), Vector3D.Normalize(leaves)) < 0.9999;

    /// <summary>
    /// Where a pilot aims once their ship has been moved: the same way off its nose as before, and level with the ship. The tunnel
    /// rights a ship that went in tilted, but not the pilot's aim, and a ship rolls to its aim as soon as its gyros are back.
    /// </summary>
    /// <param name="turn">How the move turned the ship.</param>
    /// <param name="ship">How the ship is turned now.</param>
    public static Quaternion Aim(Quaternion aim, Quaternion turn, Quaternion ship)
    {
        Quaternion carried = Quaternion.Normalize(turn * aim);
        Vector3 ahead = Vector3.Transform(Vector3.Forward, carried), up = Vector3.Transform(Vector3.Up, ship);
        return MathF.Abs(Vector3.Dot(ahead, up)) > 0.95f ? carried : Quaternion.Normalize(Quaternion.CreateFromForwardUp(ahead, Vector3.Normalize(up - ahead * Vector3.Dot(up, ahead))));
    }

    /// <summary>Where a ship is at a moment, from the middle of its lane, and how it is turned.</summary>
    /// <param name="along">How far along the lane.</param>
    /// <param name="ship">Where its leading part is from the middle of it all, and how it was turned as it went in.</param>
    /// <param name="flown">Where the ship flies the tunnel itself (<see cref="TunnelFlight.At"/>), in place of its sway and lean.</param>
    /// <param name="still">It is held steady in its lane (the ShipsSway setting off): no sway and no lean, the players' games show those (<see cref="Tilt"/>).</param>
    public static Pose At(Course course, double t, double along, Quaternion way, Pose ship, (double Across, double Up, Quaternion Turn)? flown = null, bool still = false)
    {
        (double across, double up) = flown is { } f ? (f.Across, f.Up) : still ? (0, 0) : course.Sway(t);
        Quaternion lean = Lean(course, t, way, flown?.Turn, still);
        return new Pose(Vector3D.Transform(new Vector3D(across, up, -along), way) + Vector3D.Transform(ship.At, lean), Quaternion.Normalize(lean * ship.Turn));
    }

    /// <summary>
    /// The way a ship flies on that is let out in the middle of its tunnel: where a bend has just turned it to, as it flew in there. Down the
    /// straight line of its lane it would slide off sideways, past the next opening it makes ahead of itself.
    /// </summary>
    /// <param name="turn">How the bend turns it at that moment (<see cref="TunnelFlight.At"/>). Null: it goes straight.</param>
    /// <param name="leaves">The way its tunnel leads where it comes out.</param>
    public static Vector3D LetOut(Course course, double t, Vector3D entered, Vector3D leaves, Quaternion? turn, bool still)
    {
        Vector3D ahead = Vector3D.Transform(Vector3D.Normalize(entered), Lean(course, t, Frame(entered), turn, still));
        return Vector3D.Normalize(Turns(entered, leaves) ? Vector3D.Transform(ahead, Out(entered, leaves, Quaternion.Identity)) : ahead);
    }

    /// <summary>How a ship is turned on its way, about the tunnel's own directions, not its own: it may have gone in sideways.</summary>
    private static Quaternion Lean(Course course, double t, Quaternion way, Quaternion? flown, bool still)
    {
        (double roll, double pitch, double yaw) = still ? (0, 0, 0) : course.Lean(t);
        Quaternion turn = flown ?? Quaternion.CreateFromYawPitchRoll((float)yaw, (float)pitch, (float)roll);
        return Quaternion.Normalize(way * turn * Quaternion.Inverse(way));
    }

    /// <summary>The turn from one way of facing to another: an axis in the world, as long as its angle.</summary>
    public static Vector3 Turn(Quaternion from, Quaternion to)
    {
        Quaternion d = Quaternion.Normalize(to * Quaternion.Inverse(from));
        if (d.W < 0)
            d = new Quaternion(-d.X, -d.Y, -d.Z, -d.W);
        var axis = new Vector3(d.X, d.Y, d.Z);
        float sin = axis.Length();
        return sin < 1e-6f ? Vector3.Zero : axis * (2f * MathF.Atan2(sin, d.W) / sin);
    }
}
