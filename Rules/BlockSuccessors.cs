namespace WormholeDrive.Rules;

/// <summary>
/// Blocks another one has taken the place of. A save, a blueprint or a stored ship that still names the old one is read as if the new one had
/// always stood there (Game/BlockSwap.cs), so nobody loses a block when its model is made anew under another ID.
/// <para>Only for a block with the same cells, mount faces and conveyor ports. A new look alone needs no entry: the block keeps its ID. One of
/// another shape gets none either: it would stand in its neighbours, so the old block stays in the content, out of the menu.</para>
/// </summary>
public static partial class BlockSuccessors
{
    // The ID a save names the old block by (the "Guid" of its _ServerComposition.def), and the one of the new block. If the definition of
    // the block itself (_Block.def) or of its tile in the menu got another ID as well, that one belongs here too (and WormholeDriveComponent
    // knows its kinds by the former). Entries stay for good: the world of a player who was away for a year still names the first of them.
    private static readonly Dictionary<Guid, Guid> Listed = [];

    static BlockSuccessors() => Lend(Listed);

    /// <summary>Old ID to new ID. Empty as long as no block has been replaced.</summary>
    public static IReadOnlyDictionary<Guid, Guid> All => Listed;

    /// <summary>What stands for this block today: the end of the chain if its successor was replaced as well, and the ID itself if it isn't listed.</summary>
    public static Guid Of(Guid id) => End(Listed, id);

    /// <summary>A list that leads round in a circle has no end: then nothing is replaced.</summary>
    internal static Guid End(IReadOnlyDictionary<Guid, Guid> list, Guid id)
    {
        Guid at = id;
        for (int step = 0; step <= list.Count; step++)
        {
            if (!list.TryGetValue(at, out Guid next))
                return at;
            at = next;
        }
        return id;
    }

    /// <summary>A test build puts entries of its own in here. In every other build there is nothing behind it, and the call is gone.</summary>
    static partial void Lend(Dictionary<Guid, Guid> list);
}
