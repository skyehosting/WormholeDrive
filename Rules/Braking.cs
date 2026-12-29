using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>How hard a ship can brake with the thrusters it has, and how long before a danger its pilot has to know of it.</summary>
public static class Braking
{
    /// <summary>Metres per second each second. Taken for a ship whose thrusters aren't known, and the bounds for those that are.</summary>
    public const double Unknown = 5, Weakest = 1.5, Strongest = 40;
    /// <summary>Seconds to see the warning, understand it and act.</summary>
    public const double React = 4;
    /// <summary>Seconds ahead that a warning comes at the least, and at the most.</summary>
    public const double Soonest = 5, Longest = 40;
    private const double Slight = 0.1; // a share of the way too small to need thrust of its own

    /// <summary>What the thrusters give against the way it flies, by its weight. Everything as the ship itself has its directions.</summary>
    /// <param name="positive">The thrust it has to its right, up and back (x, y, z), in newtons.</param>
    /// <param name="negative">To its left, down and ahead.</param>
    public static double Of(Vector3D positive, Vector3D negative, double mass, Vector3D velocity)
    {
        double speed = velocity.Length();
        if (!(mass > 0) || !(speed > 0) || !double.IsFinite(mass) || !double.IsFinite(speed))
            return Unknown;
        Vector3D against = velocity * (-1 / speed);
        double most = Math.Min(Along(against.X, positive.X, negative.X), Math.Min(Along(against.Y, positive.Y, negative.Y), Along(against.Z, positive.Z, negative.Z)));
        return double.IsFinite(most) ? Math.Clamp(most / mass, Weakest, Strongest) : Unknown;
    }

    private static double Along(double share, double positive, double negative) =>
        Math.Abs(share) < Slight ? double.PositiveInfinity : Math.Abs(share > 0 ? positive : negative) / Math.Abs(share);

    /// <summary>How many seconds before it is there a pilot has to be warned, to come to a stop short of it.</summary>
    public static double Lead(double speed, double braking) =>
        Math.Clamp(React + speed / (2 * Math.Max(braking, Weakest)), Soonest, Longest);
}
