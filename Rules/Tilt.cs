using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// How a ship held steady in its lane (the ShipsSway setting off) would stand had it swayed and leant as ships do with it on: moved
/// across by <paramref name="Shift"/> and turned by <paramref name="Turn"/>, both in the world's directions, about the middle of
/// everything that travels. The server flies the ship straight down its lane; the player's game looks at its ride through this, so
/// the tunnel is drawn swaying and leaning round the ship exactly as the ship would have swayed and leant in it.
/// </summary>
public readonly record struct Tilt(Vector3D Shift, Quaternion Turn)
{
    public static readonly Tilt None = new(Vector3D.Zero, Quaternion.Identity);

    /// <summary>The sway and lean a ship on this course would have, so long into its trip, in a tunnel whose directions are <paramref name="way"/> (<see cref="Flying.Frame"/>).</summary>
    public static Tilt Of(Course course, double t, Quaternion way)
    {
        Pose swayed = Flying.At(course, t, 0, way, new Pose(Vector3D.Zero, Quaternion.Identity));
        return new Tilt(swayed.At, swayed.Turn);
    }

    /// <summary>Where a spot by the steady ship would be, had the ship swayed about <paramref name="pivot"/>: so the ride is worked out from there, as before.</summary>
    public Vector3D Swayed(Vector3D pivot, Vector3D spot) => pivot + Shift + Vector3D.Transform(spot - pivot, Turn);

    /// <summary>Where something worked out round the swaying ship is to be drawn round the steady one: the other way round from <see cref="Swayed"/>.</summary>
    public Vector3D Still(Vector3D pivot, Vector3D spot) => pivot + Vector3D.Transform(spot - pivot - Shift, Quaternion.Inverse(Turn));

    /// <summary>How something that faces <paramref name="facing"/> round the swaying ship faces round the steady one.</summary>
    public Quaternion Still(Quaternion facing) => Quaternion.Normalize(Quaternion.Inverse(Turn) * facing);

    /// <summary>A direction round the swaying ship, round the steady one.</summary>
    public Vector3D StillWay(Vector3D way) => Vector3D.Transform(way, Quaternion.Inverse(Turn));

    /// <summary>(Told by the turn's axis, not by its W: that is 1 to the last bit up to a 40th of a degree, and what is eased in or out would begin with a jump of so much.)</summary>
    public bool IsNone => Shift.LengthSquared() < 1e-12 && (double)Turn.X * Turn.X + (double)Turn.Y * Turn.Y + (double)Turn.Z * Turn.Z < 1e-12;

    /// <summary>From one to the other: <paramref name="k"/> 0 is <paramref name="from"/>, 1 is <paramref name="to"/>.</summary>
    public static Tilt Between(Tilt from, Tilt to, double k) =>
        k >= 1 ? to : k <= 0 ? from : new Tilt(from.Shift + (to.Shift - from.Shift) * k, Quaternion.Normalize(Quaternion.Slerp(from.Turn, to.Turn, (float)k)));
}
