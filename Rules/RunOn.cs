namespace WormholeDrive.Rules;

/// <summary>
/// What the Citizen tunnel's walls go by between two steps of the world: how far along the ship is, less what the picture's clock
/// (<see cref="PictureClock"/>) alone would make of it. As long as both clocks keep step that is one and the same number, so it is told
/// with the tunnel's material and hardly ever anew; what it is off by meanwhile goes into where the tunnel's box stands (<see cref="Glide"/>).
/// WormholePixel.hlsl turns it back into how far along the ship is at the very moment of the picture: 6 radii for each second on its clock, and this.
/// </summary>
public sealed class RunOn
{
    /// <summary>The shader's clock begins anew every hour, and this with it: so it is told less whole hours of way, in radii.</summary>
    public const double Hour = 3600 * TunnelRoute.Speed;
    /// <summary>It is told anew once it is off by more than this, in radii.</summary>
    private const double Off = 1 / 32.0;

    /// <summary>The material's number it is told in says something small where it isn't told: what is told stands this much higher, clear of that, and is still fine to a 500th of a radius.</summary>
    public const float Above = 16384;

    /// <summary>What stands in the material for it (RefractiveIndex, WormholePixel.hlsl).</summary>
    /// <param name="otherwise">What stands there while the walls go by the world's steps.</param>
    public static float InMaterial(float? told, float otherwise) => told is { } on ? Above + on : otherwise;

    /// <summary>As told last; null while the walls go by the world's steps.</summary>
    public float? Told { get; private set; }

    /// <summary>Once for every step of the world.</summary>
    /// <param name="along">How far along the ship is, in radii.</param>
    /// <param name="shown">What the picture's clock says; not a number where that isn't known.</param>
    /// <returns>What the telling leaves out, in radii; null where it can't be told, so that all goes by the world's steps.</returns>
    public double? LeftOut(double along, double shown)
    {
        double run = along - TunnelRoute.Speed * shown;
        if (!double.IsFinite(run))
        {
            Told = null;
            return null;
        }
        double off = Told is { } told ? Math.IEEERemainder(run - told, Hour) : double.NaN;
        if (Math.Abs(off) <= Off)
            return off;
        Told = (float)Math.IEEERemainder(run, Hour);
        return Math.IEEERemainder(run - Told.Value, Hour);
    }
}
