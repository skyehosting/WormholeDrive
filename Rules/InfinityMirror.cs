using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// The mirror of a drive: rings of lights that seem to lie one behind the other, though there is only a flat glass. The shader does this for
/// every pixel (DriveLight.hlsl); the same sums stand here so that they can be held against real rings of lights behind the glass.
/// </summary>
public static class InfinityMirror
{
    /// <summary>Between two rings, in radii of the glass.</summary>
    public const double Gap = 0.26;
    /// <summary>Where the lights are on the glass, of its radius.</summary>
    public const double Edge = 0.93;
    /// <summary>How much the rows run together into the depth.</summary>
    public const double Together = 0.30;
    /// <summary>At this much of its depth the mirror is black.</summary>
    public const double Black = 0.86;

    /// <summary>
    /// How far a spot in the depth is moved against the glass, for each radius that it lies behind it, along the two sides of the glass's
    /// own picture. All by the glass's own directions as they are at that moment: so it is right however the drive is built on, wherever
    /// the ship turns to, and for every camera.
    /// </summary>
    /// <param name="look">From the eye to the glass, one long.</param>
    /// <param name="normal">Out of the glass.</param>
    /// <param name="along">The way its picture runs, one long, and <paramref name="hand"/> (1 or -1) on which side of that the other way lies.</param>
    public static (double Along, double Down) Lean(Vector3D look, Vector3D normal, Vector3D along, double hand)
    {
        Vector3D down = Vector3D.Cross(normal, along) * hand;
        double deep = Math.Max(Math.Abs(Vector3D.Dot(look, normal)), 0.05);
        return (Vector3D.Dot(look, along) / deep, Vector3D.Dot(look, down) / deep);
    }

    /// <summary>What a spot of the glass shows of the ring number so many: where on that ring it lies, as (right, down) in radii.</summary>
    /// <param name="together"><see cref="Together"/>; 0: as real rings would be seen.</param>
    public static (double Along, double Down) On(int ring, (double Along, double Down) spot, (double Along, double Down) lean, double together = Together) =>
        (spot.Along + (lean.Along + spot.Along * together) * Gap * ring, spot.Down + (lean.Down + spot.Down * together) * Gap * ring);
}
