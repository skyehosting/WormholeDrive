using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Draws something away from where it is, stiff as it is: <paramref name="From"/> is put to <paramref name="To"/>, and all the rest is
/// turned about it by <paramref name="Turn"/>. Everything that belongs to one ship is carried by the same three. A pair of places, and
/// not one whole offset: a turn is only single precision, and an offset turned round the world's middle, 10,000 km away, shakes by metres.
/// </summary>
/// <param name="From">A point of the ship, where it truly is this frame.</param>
/// <param name="To">Where that point is drawn this frame.</param>
/// <param name="Turn">Mostly none: only between a tunnel and the world beyond an exit that faces another way.</param>
public readonly record struct Carry(Vector3D From, Vector3D To, Quaternion Turn)
{
    /// <summary>Further than this from <see cref="From"/> and it isn't in the same place at all: a part of the ship that the server has moved and the rest not yet, or the other way round.</summary>
    public const double Apart = 5_000;

    public Vector3D Of(Vector3D spot) => To + Vector3D.Transform(spot - From, Turn);
    public Pose Of(in Pose place) => new(Of(place.At), Quaternion.Normalize(Turn * place.Turn));

    /// <summary>Whether something that stands here belongs to what this carries.</summary>
    public bool Holds(Vector3D spot) => (spot - From).LengthSquared() < Apart * Apart;
}
