using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// Ships that are docked together have to jump in one and the same step: a player's game is told of the place of each for itself, and the
/// word of one can come a few steps after that of the other. If one is put to the far end while the other is still at the near one, the game
/// joins them again from places thousands of kilometres apart, and what is lost in rounding stays: they sit metres off from then on.
/// </summary>
public static class OneJump
{
    /// <summary>Metres from one step to the next that no flight makes. (The fastest ship makes some 5 m.)</summary>
    public const double Far = 100;

    /// <summary>Steps after which a ship goes alone, for one of those docked to it that never gets word: half a second.</summary>
    public const int Patience = 30;

    /// <summary>Whether something is to be put far from where it is.</summary>
    public static bool Jumps(Vector3D at, Vector3D next) => Vector3D.DistanceSquared(at, next) > Far * Far;

    /// <summary>Whether one that is docked to it has word of the same jump: its newest place lies by the place the ship goes to, not by the one it leaves.</summary>
    public static bool Knows(Vector3D at, Vector3D next, Vector3D newestOfOther) => Vector3D.DistanceSquared(newestOfOther, next) < Vector3D.DistanceSquared(newestOfOther, at);
}
