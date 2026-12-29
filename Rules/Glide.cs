namespace WormholeDrive.Rules;

/// <summary>
/// How the walls of the Citizen tunnel go by evenly. They stand where the shader is told the ship has come to, and that is told in whole
/// steps (<see cref="TunnelRoute.PathSteps"/>): of the 3.2 the ship flies in one of the world's own, it was told three, three, three, three
/// and four, and a wall close by jumped by many pixels. What that leaves out, the box the tunnel is drawn on makes good: it stands so much
/// further back along the way, and every wall is where it should be to the hair.
/// The ends stay where they are. A box that stands on one isn't moved at all, for there is the opening; there it is where that end lies in
/// the gas that is told so much further on (in finer steps than the way itself, a fifth of them).
/// Classic is left as it was: its clouds, its sky and its stars stream by the picture's own clock, evenly, and a box that moved would shake
/// them. The Citizen tunnel gives way to it before an end, and this with it.
/// That is even from one step of the world to the next. Where pictures come faster or slower than those (60 a second), some show the same step
/// again or pass one over: so the walls go by the picture's own clock (<see cref="RunOn"/>), and only what that leaves out comes here. Where
/// that clock isn't known, and for a ship that flies the tunnel itself, what the steps leave out does.
/// </summary>
public static class Glide
{
    /// <summary>This near an end the tunnel is all Classic's, and from this far on all Citizen's, in radii (TunnelTo in WormholeField.hlsli).</summary>
    private const double AllClassic = 6, AllCitizen = 26;

    /// <summary>How much of the tunnel is Citizen's, 0 to 1, seen from this far off the nearest end, in radii.</summary>
    public static double Share(double toEnd)
    {
        double k = Math.Clamp((toEnd - AllClassic) / (AllCitizen - AllClassic), 0, 1);
        return k * k * (3 - 2 * k);
    }

    /// <summary>What the tunnel is drawn on, so placed that what was left out of how far along the ship is shows nowhere.</summary>
    /// <param name="left">What was left out of it (<see cref="RunOn.LeftOut"/>, or <see cref="TunnelRoute.LeftOut"/>), in radii.</param>
    /// <param name="toEnd">How far the eye is from the nearest end, in radii.</param>
    /// <param name="radius">The tunnel's radius, as the shader is told it (<see cref="TunnelRoute.PackSize"/>).</param>
    public static TunnelShape Of(TunnelShape shape, double left, double toEnd, double radius)
    {
        double over = left * Share(toEnd);
        return shape with { Along = shape.OnEnd ? shape.Along : shape.Along - over * radius, Held = shape.Held + over };
    }
}
