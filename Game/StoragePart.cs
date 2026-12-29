using System.Collections.Immutable;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.VRage.Core.Game.Definitions;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Collections;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;

namespace WormholeDrive.Game;

/// <summary>
/// The storage for ice among the parts of a drive's block (tools/content/drives/ice_storage.py): the last of them, and none in a block that comes from a
/// version before 0.14.0. The game finds a block's parts by their number, so one that has fewer or more of them than its kind fails at the first look.
/// </summary>
internal static class StoragePart
{
    /// <summary>What it is called among the parts of a block. (The game doesn't find it without.)</summary>
    public const string Tag = "WormholeIce";

    private static readonly StringId Called = StringId.Get(Tag);

    /// <summary>Under which key every world keeps it, by the kind of block; null for all blocks that have none.</summary>
    public static Guid? KeyIn(EntityCompositeDefinition? block) =>
        block != null && !block.Ids.IsDefaultOrEmpty && !block.Tags.IsDefault && block.TagIndex.TryGetValue(Called, out int at) ? block.Ids[at] : null;

    public static bool In(EntityObjectBuilder block) => KeyIn(block.Definition) is { } key && block.ObjectBuilders?.Keys.IndexOf(key) >= 0;

    /// <summary>Gives a block that came without it an empty one. Leaves every other as it is.</summary>
    public static void Add(EntityCompositeDefinition? block, KeyedList<Guid, object?>? parts)
    {
        if (block == null || parts == null || block.Ids.IsDefault || parts.Count != block.Ids.Length - 1) // (nearly every block ends here)
            return;
        if (KeyIn(block) is not { } key || parts.Keys.IndexOf(key) >= 0)
            return;
        int at = block.Ids.IndexOf(key);
        EntityObjectBuilder fresh = Singleton<DefinitionManager>.Instance.GetPostProcessor<DefaultPrefabsPostProcessor>().GetDefaultOBFor(block).DeepClone();
        parts.Insert(key, at, fresh.ObjectBuilders[at]);
    }

    /// <summary>Takes it out of a block for a game that doesn't know it.</summary>
    public static void Remove(EntityCompositeDefinition? block, KeyedList<Guid, object?>? parts)
    {
        if (parts != null && KeyIn(block) is { } key && parts.Keys.IndexOf(key) is var at and >= 0)
            parts.RemoveAt(at);
    }

    /// <summary>What a save says of a kind of block is taken from the first one in it: its list of kinds of parts is made to fit the list of their keys.</summary>
    /// <param name="keys">The keys, as the version that saved it had them.</param>
    public static ImmutableArray<Type?> Fitted(EntityCompositeDefinition? block, ImmutableArray<Guid> keys, ImmutableArray<Type?> kinds)
    {
        if (keys.IsDefault || kinds.IsDefault || keys.Length == kinds.Length || KeyIn(block) is not { } key)
            return kinds;
        int at = keys.IndexOf(key);
        return at < 0 && kinds.Length == keys.Length + 1 ? kinds.RemoveAt(kinds.Length - 1) // (it was the last)
            : at >= 0 && kinds.Length == keys.Length - 1 ? kinds.Insert(at, typeof(InventoryObjectBuilder)) : kinds;
    }
}
