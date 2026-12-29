using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Where a ship is drawn, part by part. The server moves all its parts in one step, but a player's game may hear of one of them (a grid, a
/// wheel, somebody aboard) a frame or two after another. So each part goes by where it is itself: <paramref name="Now"/> for those that stand
/// where the ship does, <paramref name="Before"/> for those that still stand where it was.
/// </summary>
public readonly record struct Picture(Carry Now, Carry? Before)
{
    /// <summary>How something at this place is drawn; null: where it is.</summary>
    public Carry? For(Vector3D spot) => Now.Holds(spot) ? Now : Before is { } before && before.Holds(spot) ? before : null;
}
