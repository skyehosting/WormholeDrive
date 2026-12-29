using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// An opening that somebody goes through, as their glass is told of it. The shader of that glass (WormholeGlass.hlsl) leaves out,
/// pixel by pixel, what of a window or a visor is out of sight there: what the shroud does for the hull, for the see-through things
/// it can't cover. Told by where it stands in the world, which never changes, and what does change in coarse steps, so that it has to be
/// told again hardly more than as somebody begins or ends to go through, never every frame: telling makes the renderer go over all its
/// materials.
/// </summary>
/// <param name="Stands">Where it stands in the world.</param>
/// <param name="Way">From it to where the ship is hidden.</param>
/// <param name="Radius">In metres.</param>
/// <param name="Open">How far from its middle it is seen through, in metres.</param>
/// <param name="Deep">How far behind it all glass is of those who go through, in metres: further off it may be another's, who has an opening of their own there.</param>
/// <param name="Inside">The eyes are of the ship going through: once past the opening they are in its tunnel, and see all of it.</param>
public readonly record struct GlassCut(Vector3D Stands, Vector3D Way, double Radius, double Open, double Deep, bool Inside)
{
    /// <summary>As many as the glass can be told of at once (WormholeGlass.hlsl has the same number).</summary>
    public const int Most = 8;

    private const int EdgeSteps = 16;       // from not open at all to all the way
    private const double DepthStep = 25;    // metres, or the radius of a larger opening
    private const double Ahead = 3;         // metres they may be further in by the time it is drawn

    /// <param name="stage">Of the opening (<see cref="MouthCycle.Stage"/>).</param>
    /// <param name="seed">Which way it gives way (<see cref="MouthCycle.Seed"/>).</param>
    /// <param name="deep">How far behind it all is theirs, in radii (<c>WhoPasses.Room</c>); mostly far further than any ship reaches.</param>
    /// <remarks>
    /// While its edge moves it is told as wide as it is clear all the way round, and rather less than more: a last window seen past its
    /// torn points goes a moment before the edge has closed over it.
    /// </remarks>
    public static GlassCut Of(Vector3D stands, Vector3D way, double radius, double stage, int seed, double deep, bool inside)
    {
        double open = Math.Floor(Math.Min(1, MouthCycle.Inscribed(stage, seed)) * EdgeSteps) / EdgeSteps, step = Math.Max(radius, DepthStep);
        return new(stands, Vector3D.Normalize(way), radius, open * radius, Math.Ceiling((deep * radius + Ahead) / step) * step, inside);
    }

    /// <summary>Those to tell of, where there are more than can be told: the nearest to the eye. In the order they came in, so that it takes more than a look round to change them.</summary>
    public static GlassCut[] Told(IReadOnlyList<GlassCut> all, Vector3D eye) => all.Count <= Most ? all.ToArray()
        : Enumerable.Range(0, all.Count).OrderBy(i => (all[i].Stands - eye).LengthSquared()).Take(Most).Order().Select(i => all[i]).ToArray();
}
