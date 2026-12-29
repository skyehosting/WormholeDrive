using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>Whether a docked ship still sits where it sat before a trip, against the ship it is docked to.</summary>
public static class DockShift
{
    /// <summary>Seconds after coming out at which it is looked at.</summary>
    public static readonly double[] Looks = [1, 3, 10, 30];

    /// <summary>Further off than this it isn't shifted, it has undocked and flown off.</summary>
    public const double Gone = 50;

    private const double Metres = 0.05, Degrees = 0.5;

    /// <summary>How far it is off, in metres and degrees.</summary>
    public static (double Metres, double Degrees) Between(Vector3 sat, Quaternion turned, Vector3 sits, Quaternion turnedNow)
    {
        double dot = Math.Min(1, Math.Abs(Quaternion.Dot(turned, turnedNow)));
        return ((sits - sat).Length(), 2 * Math.Acos(dot) * 180 / Math.PI);
    }

    public static bool Shifted((double Metres, double Degrees) off) => off.Metres < Gone && Off(off.Metres, off.Degrees);

    /// <summary>Further from its place than how exactly the game reckons.</summary>
    public static bool Off(double metres, double degrees) => metres > Metres || degrees > Degrees;
}
