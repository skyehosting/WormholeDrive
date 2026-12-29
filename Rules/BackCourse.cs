using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>A ship on its way to the back of an opening, where the dark passage begins.</summary>
/// <param name="Metres">From its bow to the opening, along the way it flies.</param>
/// <param name="Seconds">Until its bow is there, as fast as it flies now.</param>
/// <param name="Off">How far from the opening's middle it will pass its plane, in the opening's radii: up to 1 it goes in.</param>
public readonly record struct BackCourse(double Metres, double Seconds, double Off)
{
    private const double Drifts = 1; // m/s towards the opening: slower than this it isn't flying there

    /// <summary>Null for a ship that is before the opening, or comes no nearer.</summary>
    /// <param name="from">The ship's middle, from the middle of the opening.</param>
    /// <param name="inwards">The way the opening's tunnel runs: its back is on that side, and whoever goes in there flies against it.</param>
    /// <param name="reach">From the ship's middle to its bow, in metres.</param>
    public static BackCourse? Of(Vector3D from, Vector3D velocity, Vector3D inwards, double radius, double reach)
    {
        Vector3D axis = Vector3D.Normalize(inwards);
        double behind = Vector3D.Dot(from, axis), nearing = -Vector3D.Dot(velocity, axis), speed = velocity.Length();
        if (!(behind > 0) || !(nearing >= Drifts) || !(radius > 0) || !double.IsFinite(speed))
            return null;
        double seconds = behind / nearing, metres = Math.Max(0, speed * seconds - Math.Max(0, reach));
        return new BackCourse(metres, metres / speed, (from + velocity * seconds).Length() / radius);
    }
}
