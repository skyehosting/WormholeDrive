using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>What a picture keeps clear of: the player's own ship, or another that has been moved on already in this frame.</summary>
/// <param name="Was">Its middle, in metres ahead of the player's own ship's, and how fast that went, a frame ago; <paramref name="Now"/>: now.</param>
/// <param name="Order">How far it truly has come on its way (<see cref="FlownShip.Order"/>); NaN: not known, or the player's own.</param>
/// <param name="Aside">Across and up from the tunnel's middle line, and how fast that changes.</param>
public readonly record struct Next(Heading Was, Heading Now, double Half, double Wide, Vector3D Aside, Vector3D AsideSpeed, double Order = double.NaN)
{
    /// <summary>Metres, at the least, between two ships one behind the other.</summary>
    public const double Room = 2;

    /// <summary>How far apart its middle and another's are where one ends and the other begins, and a little more.</summary>
    public double Clear(in Sighted other) => Half + other.Half + Room;

    /// <summary>Another is behind it or ahead of it in one line, and not beside it (nor in it, as two may be that come up out of the mist far off: those are left to part).</summary>
    /// <param name="aside">Where the other is, across and up; <paramref name="was"/>: and in metres ahead of the player's own ship, a frame ago.</param>
    public bool InLine(Vector3D aside, double was, in Sighted other) =>
        (aside - Aside).Length() < Wide + other.Wide + 1 && Math.Abs(was - Was.At) > Clear(other) - 2 * Room;
}
