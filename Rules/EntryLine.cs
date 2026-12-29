using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>What somebody reads who flies up to an entrance: how far it leads, and that whoever opened it can shut it on them.</summary>
public static class EntryLine
{
    public const double Near = 400;
    private const double Slowest = 2;

    /// <summary>Whether they fly towards an opening they could go into: near it, on the side ships go in from, and on a course that leads there.</summary>
    /// <param name="axis">The way ships go through it.</param>
    public static bool Approaches(Vector3D at, Vector3D velocity, Vector3D centre, Vector3D axis, double radius)
    {
        Vector3D to = centre - at;
        double speed = velocity.Length(), ahead = speed > 0 ? Vector3D.Dot(to, velocity) / speed : 0;
        return speed >= Slowest && to.Length() <= Near + radius && ahead > 0 && Vector3D.Dot(to, axis) > 0
            && (to - velocity / speed * ahead).Length() < 2 * radius;
    }

    /// <param name="place">Where it leads, if everybody may know: the server's own gates.</param>
    /// <param name="canBeShut">Whether somebody can shut it with people inside.</param>
    /// <param name="hasDrive">Whether there is a drive aboard, to get on from wherever they drop out.</param>
    public static string Text(string? place, double kilometres, bool canBeShut, bool hasDrive)
    {
        if (place != null)
            return $"To {place}.";
        string far = $"{ShutdownText.Km(kilometres)}.";
        return !canBeShut ? far : $"{far} Its opener can shut it while you are inside.{(hasDrive ? "" : " You have no wormhole generator. If this tunnel is shut, you are on your own.")}";
    }
}
