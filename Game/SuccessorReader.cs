using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.RegularExpressions;
using Keen.Game2.Simulation.GameSystems.Progression;
using Keen.Game2.Simulation.GameSystems.Toolbars;
using Keen.Game2.Simulation.GameSystems.Toolbars.Targets;
using Keen.Game2.Simulation.RuntimeSystems.Saves;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.DCS.Serialization;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Serialization;
using Keen.VRage.Library.Serialization.Migrations;
using Keen.VRage.Library.Serialization.Serializers;
using Keen.VRage.Library.Utils;
using WormholeDrive.Rules;

namespace WormholeDrive.Game;

/// <summary>
/// Puts the successors of old blocks (<see cref="BlockSuccessors"/>) into one save while the game reads it (<see cref="BlockSwap"/>). The game hands
/// over what was saved as names and values, before it makes anything of it.
/// </summary>
internal sealed partial class SuccessorReader
{
    /// <summary>What else names blocks in a save, besides the blocks themselves: hotbars, what players have unlocked, projections being placed.</summary>
    private static readonly HashSet<Type> Mentions =
    [
        typeof(ToolbarActionBlock), typeof(ToolbarActionTargetKind), typeof(BlockGroupToolbarTile), typeof(BlockKindToolbarTile), typeof(BlockListToolbarTile),
        typeof(PlayerProgressionData), typeof(FactionProgressionData), typeof(BuildingInfoComponentObjectBuilder),
    ];

    private readonly ImmutableArray<MigrationInfo> _kinds, _blocks, _mentions;
    private readonly Dictionary<Guid, Guid> _known = [];
    private readonly Dictionary<Guid, SuccessorBlock> _successors = [];
    private readonly Dictionary<Guid, Rearranged> _rearranged = [];
    private readonly SwapNews _news = new();
    /// <summary>Which kinds of blocks the save has is read first: with none to replace, its blocks are read the fast way, as ever.</summary>
    private bool _none;

    private sealed record Rearranged(int[] Places, IReadOnlyList<(Guid Id, Type? Kind)> Parts);

    public SuccessorReader(Version version)
    {
        _kinds = [new MigrationInfo(version, (ref dynamic read) => Try(Kinds, read as GenericObject))];
        _blocks = [new MigrationInfo(version, (ref dynamic read) => Try(Block, read as GenericObject))];
        _mentions = [new MigrationInfo(version, (ref dynamic read) => Try(Mention, read as GenericObject))];
    }

    /// <summary>A world must load, whatever goes wrong here: an error would end the reading of the whole save.</summary>
    private static void Try(Action<GenericObject> change, GenericObject? read)
    {
        try
        {
            if (read != null)
                change(read);
        }
        catch (Exception ex)
        {
            WormholePlugin.Say($"something of a save couldn't be brought up to date and is left as it is ({read?.Type?.Name}): {ex}");
        }
    }

    /// <summary>What it goes by in the game's own data and this game doesn't have. If there is anything, no save is touched.</summary>
    public static IReadOnlyList<string> Missing()
    {
        (Type Type, string Member)[] needed =
        [
            (typeof(EOBUpdateContext), "Snapshots"), (typeof(EOBSnapshot), "Definition"), (typeof(EOBSnapshot), "Components"), (typeof(EOBSnapshot), "ObjectBuilders"),
            (typeof(EntityObjectBuilderObjectBuilder), "Definition"), (typeof(EntityObjectBuilderObjectBuilder), "ObjectBuilders"), (typeof(EntityObjectBuilderObjectBuilder), "DebugName"),
            (typeof(KeyedCollectionPair<Guid, object>), "Key"), (typeof(KeyedCollectionPair<Guid, object>), "Value"),
            (typeof(FunctionalBlockObjectBuilder), "DisplayName"), (typeof(ToolbarActionBlock), "Label"), (typeof(Keen.VRage.Library.Localization.LocalizableText), "RawText"),
        ];
        return [.. needed.Where(n => n.Type.GetMember(n.Member, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Length == 0).Select(n => $"{n.Type.Name}.{n.Member}")];
    }

    /// <summary>What is to be done with everything of this type in the save.</summary>
    public ImmutableArray<MigrationInfo> For(Type type)
    {
        if (type == typeof(SessionComponentsSnapshot))
            _news.World = true;
        return type == typeof(EOBUpdateContext) ? _kinds
            : type == typeof(EntityObjectBuilderObjectBuilder) && !_none ? _blocks
            : Mentions.Contains(type) ? _mentions : [];
    }

    /// <summary>The save's list of the kinds of blocks in it, and which parts each has: what its blocks are read by.</summary>
    private void Kinds(GenericObject save)
    {
        _none = true;
        if (!save.TryGetValue("Snapshots", out object? list) || list is not GenericDictionary<Guid, object> kinds)
            return;
        foreach (Guid old in BlockSuccessors.All.Keys)
        {
            try
            {
                if (!kinds.TryGetValue(old, out object? value) || value is not GenericObject kind || !Replaced(old, out SuccessorBlock? successor))
                    continue;
                Kind(kinds, old, kind, successor);
                _none = false;
            }
            catch (Exception ex)
            {
                _known[old] = old; // (Kind changes the list last: the blocks still go with it)
                WormholePlugin.Say($"the block {old} couldn't be replaced, it is left as it is: {ex}");
            }
        }
    }

    private void Kind(GenericDictionary<Guid, object> kinds, Guid old, GenericObject kind, SuccessorBlock successor)
    {
        (Guid Id, Type? Kind)[] saved = Parts(kind);
        Guid[] renamed = PartMatch.Renamed(saved, successor.Parts);
        GenericList<Guid> listed = Listed(renamed, kind["Components"]);
        if (kinds.TryGetValue(successor.Id, out object? there))
        {
            // The save has both: the old ones are put in the order of the new.
            saved = [.. saved.Select((part, i) => (renamed[i], part.Kind))];
            if (Parts((GenericObject)there!) is var wanted && !wanted.SequenceEqual(saved))
                _rearranged[old] = new Rearranged(PartMatch.Places(saved, wanted), wanted);
            kinds.Remove(old);
            return;
        }
        kinds.Remove(old);
        (kind["Definition"], kind["Components"]) = (successor.Id, listed);
        kinds.Add(successor.Id, kind);
    }

    private void Block(GenericObject block)
    {
        if (!block.TryGetValue("Definition", out object? id) || id is not Guid old || !Replaced(old, out SuccessorBlock? successor))
            return;
        block["Definition"] = successor.Id;
        if (block.TryGetValue("ObjectBuilders", out object? kept) && kept is GenericList<object> parts)
        {
            foreach (GenericObject part in ((System.Collections.IEnumerable)parts).OfType<GenericObject>())
                Rename(part["Value"] as GenericObject, "DisplayName", successor);
            if (_rearranged.TryGetValue(old, out Rearranged? order))
                Rearrange(parts, order);
        }
        string was = block.TryGetValue("DebugName", out object? name) && name is string called ? called : old.ToString();
        block["DebugName"] = successor.Name;
        _news.Replaced(was, successor.Name);
    }

    /// <summary>Everything in it that names an old block names the new one.</summary>
    private void Mention(GenericObject place)
    {
        foreach (string name in place.Keys.ToArray())
            switch (place[name])
            {
                case Guid id when Now(id) is var now && now != id:
                    place[name] = now;
                    if (Replaced(id, out SuccessorBlock? successor))
                        Rename(place, "Label", successor);
                    break;
                case GenericList<EntityCompositeDefinition> kinds:
                    EntityCompositeDefinition?[] named = [.. ((System.Collections.IEnumerable)kinds).Cast<EntityCompositeDefinition?>()];
                    if (!named.Any(kind => kind != null && Now(kind.Guid) != kind.Guid))
                        break;
                    kinds.Clear();
                    foreach (EntityCompositeDefinition? kind in named.Select(Now).Distinct()) // (it may have the new one as well)
                        kinds.Add(kind);
                    break;
            }
    }

    private bool Replaced(Guid id, [NotNullWhen(true)] out SuccessorBlock? successor)
    {
        successor = null;
        return Now(id) is var now && now != id && _successors.TryGetValue(now, out successor);
    }

    /// <summary>What stands for it now; the ID itself if it isn't listed, or if its successor isn't in the content.</summary>
    private Guid Now(Guid id)
    {
        if (!BlockSuccessors.All.ContainsKey(id))
            return id;
        if (_known.TryGetValue(id, out Guid now))
            return now;
        now = BlockSuccessors.Of(id);
        if (now != id && SuccessorBlock.Find(now) is { } block)
            _successors[now] = block;
        else if (now != id && (!Singleton<DefinitionManager>.Instance.TryGetDefinition(now, out Definition? other) || other is EntityCompositeDefinition))
        {
            WormholePlugin.Say($"the block {id} was to be replaced by {now}, but that one isn't in the content: it is left as it is.");
            now = id;
        }
        return _known[id] = now;
    }

    private EntityCompositeDefinition? Now(EntityCompositeDefinition? kind) =>
        kind != null && Now(kind.Guid) is var now && now != kind.Guid && Singleton<DefinitionManager>.Instance.TryGetDefinition<EntityCompositeDefinition>(now, out var successor) ? successor : kind;

    private static (Guid Id, Type? Kind)[] Parts(GenericObject kind) =>
        [.. ((System.Collections.IEnumerable)kind["Components"]!).Cast<Guid>().Zip(((System.Collections.IEnumerable)kind["ObjectBuilders"]!).Cast<Type?>())];

    private static GenericList<Guid> Listed(Guid[] ids, object? like)
    {
        var list = new GenericList<Guid>((like as IGenericType)!.Type!);
        foreach (Guid id in ids)
            list.Add(id);
        return list;
    }

    private static void Rearrange(GenericList<object> parts, Rearranged order)
    {
        object?[] had = [.. ((System.Collections.IEnumerable)parts).Cast<object?>()];
        parts.Clear();
        for (int i = 0; i < order.Places.Length; i++)
            parts.Add(order.Places[i] >= 0 ? had[order.Places[i]] : new GenericObject(typeof(KeyedCollectionPair<Guid, object>))
            {
                ["Key"] = order.Parts[i].Id, ["Value"] = order.Parts[i].Kind is { } kind ? new GenericObject(kind) : null,
            });
    }

    /// <summary>A block nobody has named is called what its kind is called. The name a player gave it stays.</summary>
    private static void Rename(GenericObject? kept, string member, SuccessorBlock successor)
    {
        if (kept != null && kept.TryGetValue(member, out object? name) && name is GenericObject text && text.TryGetValue("RawText", out object? raw) && raw is string shown)
            text["RawText"] = KindName().Replace(shown, _ => successor.Shown);
    }

    /// <summary>How the game writes the name of a kind of block: the key of its text, and its size.</summary>
    [GeneratedRegex(@"\{Loc:[^{}]+\} \{BLOCK_SIZE:[0-9a-fA-F-]{36}\}")]
    private static partial Regex KindName();
}
