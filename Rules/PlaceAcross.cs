using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Where across an opening a ship comes out of it: where it went in at the other end, so that those who flew side by side still do, and
/// whoever flew below a big ship comes out below it. Places are told across (X) and up (Y) in the tunnel's own directions (<see cref="Way.Aside"/>).
/// The server lets the ship out there, and the player's own game brings the tunnel round it to that place before.
/// </summary>
public static class PlaceAcross
{
    /// <summary>What of the opening's radius a ship keeps within: the edge is alive, and waves.</summary>
    private const double Within = 0.9;
    /// <summary>For so many seconds before a ship is let out its tunnel drifts from the middle to its place.</summary>
    public const double Drifts = 3;

    /// <summary>Its place at the exit: nearer to the middle where the exit is smaller than the entrance, never further from it, and never so far out that the ship would touch the edge.</summary>
    /// <param name="wentIn">Its place as it was taken in.</param>
    /// <param name="width">The ship's whole width: the circle it fits in.</param>
    public static Vector3D AtExit(Vector3D wentIn, double entranceRadius, double exitRadius, double width)
    {
        double off = wentIn.Length(), room = Math.Max(0, Within * exitRadius - width / 2);
        return off < 1e-6 ? Vector3D.Zero : wentIn * Math.Min(Math.Min(1, exitRadius / Math.Max(entranceRadius, 1e-6)), room / off);
    }

    /// <summary>A place as metres in the world, turned from the way the ship went in to the way it comes out as the ship itself is (<see cref="Flying.Out"/>).</summary>
    public static Vector3D InWorld(Vector3D place, Vector3D entered, Vector3D leaves) =>
        Vector3D.Transform(Vector3D.Transform(place, Flying.Frame(entered)), new Way(default, leaves).TurnFrom(new Way(default, entered)));

    /// <summary>
    /// Where the tunnel's middle line is from the ship in it: first where the opening's was as it went in, soon right round it, and at the
    /// end where the exit's will be. (Always between two of these, so the ship never comes nearer to the wall than it was in either opening.)
    /// </summary>
    /// <param name="settled">How far it has drifted from the first to the middle (<see cref="Settling"/>).</param>
    /// <param name="left">Seconds until the ship is let out.</param>
    public static Vector3D TunnelFrom(Vector3D wentIn, Vector3D place, double settled, double left)
    {
        double k = Math.Clamp(1 - left / Drifts, 0, 1);
        k *= k * (3 - 2 * k);
        return wentIn * (-(1 - settled) * (1 - k)) - place * k;
    }
}
