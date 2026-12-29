using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// The middle of a tunnel that winds, as a player's game draws it round a ship that flies its bends (<see cref="TunnelFlight"/>). The ships
/// themselves keep to the straight line of their lane, each turned as the way turns where it is; so the tunnel is drawn with its middle on
/// that line at the player's own ship, and ahead and behind it bends away from it. Whoever flies there is drawn as far aside
/// (<see cref="At"/>): in the middle of the tunnel, and round the bend before the player is.
/// </summary>
/// <param name="Line">The lane's line, from the middle of the player's ship.</param>
/// <param name="Origin">Where the shader's sums of it begin, in metres along the line (<see cref="TunnelShape.Origin"/>).</param>
/// <param name="Size">The tunnel's radius, as the shader is told it.</param>
/// <param name="Path">How far along the shader is told that place is, in radii.</param>
/// <param name="Bend">How much the tunnel winds (<see cref="TunnelFlight.ShaderBend"/>, and less as the sums run out).</param>
public readonly record struct BentWay(Way Line, double Origin, double Size, double Path, double Bend)
{
    /// <summary>Drawn this much further aside, in metres: what is left of how it was drawn round another ship, for a player who has just crossed over from it.</summary>
    public Vector3D Left { get; init; }

    /// <summary>How far the tunnel's middle is off the line at a place along it, across and up, in metres and the world's directions.</summary>
    public Vector3D At(double along) => Sum(along) - Sum(0) + Left;

    /// <summary>How far aside the box has to stand that the shader draws it on.</summary>
    public Vector3D Box => Left - Sum(0);

    private Vector3D Sum(double along)
    {
        Vec2 off = TunnelFlight.Axis((along - Origin) / Size, Path / TunnelRoute.Speed, Bend);
        return Vector3D.Transform(new Vector3D(off.X, off.Y, 0) * Size, Flying.Frame(Line.Axis));
    }

    /// <summary>Nobody is drawn away from their place who is this near, hull to hull in metres, and all the way only from there on: a ship that could be touched is where it is seen.</summary>
    public const double Near = 20, Far = 60;

    /// <summary>How much of that counts for a ship so far off.</summary>
    public static double Share(double gap)
    {
        double k = Math.Clamp((gap - Near) / (Far - Near), 0, 1);
        return k * k * (3 - 2 * k);
    }
}
