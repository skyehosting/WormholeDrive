using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// The line that ships fly along, through an opening and on: a point on it and the way of travel. Places are told by it as metres along
/// it, and metres across and up from it in the tunnel's own directions (<see cref="Flying.Frame"/>), so that a place in one tunnel can
/// be found again in another, or beyond its exit, turned as the server turns the ship itself (<see cref="Flying.Out"/>).
/// This is the one place that knows the line is straight: a tunnel that winds would bend it here, and nowhere else.
/// </summary>
public readonly record struct Way(Vector3D Middle, Vector3D Axis)
{
    public double Along(Vector3D spot) => Vector3D.Dot(spot - Middle, Axis);

    /// <summary>Across (X) and up (Y) from the line; Z is 0.</summary>
    public Vector3D Aside(Vector3D spot) => Across(spot - Middle);

    /// <summary>What of a direction, or a speed, goes across and up.</summary>
    public Vector3D Across(Vector3D v)
    {
        Vector3D local = Vector3D.Transform(v - Axis * Vector3D.Dot(v, Axis), Quaternion.Inverse(Flying.Frame(Axis)));
        return new Vector3D(local.X, local.Y, 0);
    }

    public Vector3D Place(double along, Vector3D aside) => Middle + Axis * along + Vector3D.Transform(aside, Flying.Frame(Axis));

    /// <summary>How something that is somewhere along <paramref name="from"/> is turned to be drawn along this one.</summary>
    public Quaternion TurnFrom(in Way from) => Flying.Turns(from.Axis, Axis) ? Flying.Out(from.Axis, Axis, Quaternion.Identity) : Quaternion.Identity;
}
