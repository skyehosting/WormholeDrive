using Keen.VRage.Core;
using Keen.VRage.DCS.Accessors;

namespace WormholeDrive.Game.Client;

/// <summary>A part that moves on a block, as the game hangs it there.</summary>
internal static class HungPart
{
    /// <summary>
    /// Where it hangs on its block: what it is told again when it is moved. (The game's own GetRelativeTransform goes on up to the ship and
    /// gives the place there. Told that, a part flies off its block, as far again as the block is from the middle of the ship.)
    /// </summary>
    public static RelativeTransform OnBlock(DEntityContext part) => part.TryGet(out RelativeTransform hung) ? hung : RelativeTransform.Identity;
}
