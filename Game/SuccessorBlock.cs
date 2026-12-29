using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core.Game.Definitions;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;

namespace WormholeDrive.Game;

/// <summary>A block that takes the place of an older one (<see cref="Rules.BlockSuccessors"/>), as the game's content has it.</summary>
/// <param name="Name">Of its definition, for the log.</param>
/// <param name="Shown">What it is called where nobody has given it a name.</param>
/// <param name="Parts">Its parts in order, each with the kind of data it keeps in a save, if any.</param>
internal sealed record SuccessorBlock(Guid Id, string Name, string Shown, IReadOnlyList<(Guid Id, Type? Kind)> Parts)
{
    /// <summary>Null if the content has no such block, or none that can be built. (Asked for one kind of definition the game throws if the ID is another kind's, a tile's of the menu, say.)</summary>
    public static SuccessorBlock? Find(Guid id)
    {
        DefinitionManager content = Singleton<DefinitionManager>.Instance;
        if (!content.TryGetDefinition(id, out Definition? found) || found is not EntityCompositeDefinition made
            || !content.GetPostProcessor<DefaultPrefabsPostProcessor>().DefaultPrefabs.TryGetValue(made, out PrefabDefinition? prefab))
            return null;
        EntityObjectBuilder fresh = prefab.Get();
        var parts = made.Ids.Select((part, i) => (part, fresh.ObjectBuilders[i]?.GetType())).ToArray();
        string shown = made.TryGetDefinition<CubeBlockComponent, CubeBlockDefinition>()?.LocalizableBlockTypeDisplayName.RawText ?? "";
        return new SuccessorBlock(id, Path.GetFileNameWithoutExtension(made.DebugName), shown, parts);
    }
}
