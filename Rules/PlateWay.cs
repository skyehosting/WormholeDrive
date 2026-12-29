using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// How a plate of a Prototech drive's armour opens: it swings on its hinge, or lifts off, slides along the drive and turns a little round it.
/// A plate's own x points out of the drive, its z the way it slides, and its zero is on its hinge (tools/content/drives/moving_part.py, whose sums these are).
/// </summary>
/// <param name="Swing">Degrees round its own y.</param>
/// <param name="Lift">Metres along its own x, and <paramref name="Slide"/> along its own z.</param>
/// <param name="Turn">Degrees round the drive.</param>
/// <param name="Late">How far open the others are when it begins to slide and turn.</param>
public readonly record struct PlateWay(double Swing, double Lift, double Slide, double Turn, double Late = 0.22)
{
    /// <summary>The middle of a drive's cells, in the grid's measure: the line from its front to its back goes through it.</summary>
    private static readonly Vector3 Middle = new(0.125f, 0.125f, 0);

    /// <summary>Where it is when it is so far open, 0 to 1.</summary>
    /// <param name="shut">Where the game has hung it, and <paramref name="turned"/> how: that is how it lies when it is shut.</param>
    public (Vector3 At, Quaternion Turned) Open(Vector3 shut, Quaternion turned, double open)
    {
        double up = open > 0.2 ? Step(open / 0.7) : open * Step(0.2 / 0.7) / 0.2, go = Step((open - Late) / (1 - Late));
        Vector3 along = turned * Vector3.UnitZ;
        Quaternion round = Turned(along, Turn * go);
        Vector3 at = shut + turned * Vector3.UnitX * (float)(Lift * up) + along * (float)(Slide * go);
        return (Middle + round * (at - Middle), round * turned * Turned(Vector3.UnitY, Swing * open));
    }

    private static Quaternion Turned(Vector3 round, double degrees) => Quaternion.CreateFromAxisAngle(round, (float)(degrees * Math.PI / 180));

    private static double Step(double x) => Math.Clamp(x, 0, 1) is var t ? t * t * (3 - 2 * t) : 0;
}
