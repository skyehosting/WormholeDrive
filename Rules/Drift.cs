using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Free flight inside a tunnel, for people who have left their ship: everything in there flies on together, so to them the
/// tunnel stands still, its walls hold them in, and they come to rest against it and not against space far behind.
/// </summary>
public static class Drift
{
    /// <summary>The game's jetpack lets go of a ship at 100 m (MaxRelativeDistance) and then brakes against space: short of that we take over.</summary>
    public const double Lock = 85;
    /// <summary>This near to a ship's hull they belong with it as it leaves.</summary>
    public const double Near = 25;
    private const double Fastest = 70, Out = 450; // m/s against the tunnel; metres ahead of or behind every ship

    /// <summary>
    /// Whether the ship someone afloat travels with leaves without them: it is all but out, and they aren't by it. Never as its tunnel is
    /// shut: every ship comes out at a place of its own then, perhaps kilometres apart, and they belong at that of theirs.
    /// </summary>
    /// <param name="remaining">Seconds until it is out.</param>
    /// <param name="running">For how many seconds before that it runs up to the exit.</param>
    /// <param name="far">How far they are from its hull.</param>
    public static bool LeftBehind(double remaining, double running, double far, bool shut) => !shut && remaining < Math.Max(3, running) && far > Near;

    /// <param name="against">Their speed against the tunnel.</param>
    /// <param name="aside">Where they are from the tunnel's middle line.</param>
    /// <param name="beyond">How far ahead of the first ship (or, below 0, behind the last) they are along <paramref name="axis"/>; 0 between them.</param>
    /// <param name="braking">Nothing else slows them: their dampeners are off and they give no thrust.</param>
    /// <returns>The speed against the tunnel they should have.</returns>
    public static Vector3D Speed(Vector3D against, Vector3D aside, double radius, Vector3D axis, double beyond, bool braking, double seconds)
    {
        Vector3D v = braking ? against * Math.Exp(-0.9 * seconds) : against;
        double off = aside.Length(), wall = 0.80 * radius;
        if (off > wall)
        {
            Vector3D outward = aside / off;
            double back = -Math.Min(12, (off - wall) * 0.8), going = Vector3D.Dot(v, outward);
            if (going > back)
                v += outward * (back - going) * Math.Min(1, 6 * seconds);
        }
        if (Math.Abs(beyond) > Out)
        {
            double way = Math.Sign(beyond), going = Vector3D.Dot(v, axis) * way, back = -Math.Min(40, (Math.Abs(beyond) - Out) * 0.5);
            if (going > back)
                v += axis * way * (back - going) * Math.Min(1, 4 * seconds);
        }
        return v.Length() > Fastest ? v * (Fastest / v.Length()) : v;
    }
}
