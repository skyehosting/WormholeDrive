using System.Collections.Immutable;
using System.Reflection;
using HarmonyLib;
using Keen.Game2.Client.GameSystems.Render;
using Keen.Game2.Client.WorldObjects.CubeBlocks.Render;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Model;
using Keen.VRage.Core.Render.Materials;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Client.Render;
using Keen.VRage.Library.Collections.Readers;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.Materials;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The models a ship or a person is drawn with: those of its blocks, of their moving parts, and of people's bodies. (Armour isn't
/// among them: the game draws that by the piece, <see cref="PassingHull"/>.)
/// </summary>
internal static class DrawnModels
{
    /// <summary>
    /// One of them. A block that is built on, damaged or taken off gets another model or none, and the renderer lets go of the old one:
    /// it must never be told anything of that one again, or it stops the game. So what holds it is asked first whether it still does.
    /// </summary>
    public sealed class Drawn(Entity on, ModelEntity model, ResourceHandle kind, bool moves, Func<ModelEntity> now)
    {
        /// <summary>The block, the part or the person it stands for, and stands with.</summary>
        public Entity On => on;
        public ModelEntity Model => model;
        /// <summary>Which model it is, of all there are.</summary>
        public ResourceHandle Kind => kind;
        /// <summary>It moves on the ship by itself, as a door, a turret or somebody does.</summary>
        public bool Moves => moves;
        public bool Alive => model.IsValid && now().Id.Equals(model.Id);
    }

    private static readonly FieldInfo? OfBlock = AccessTools.Field(typeof(BlockRenderComponent), "_renderer"), OfPart = AccessTools.Field(typeof(BlockSubpartRenderComponent), "_renderer");
    // What the game has put on a block for now in place of its model's own materials: a screen that is lit, say. By who put it there, and by model.
    private static readonly FieldInfo? PutOn = AccessTools.Field(typeof(BlockModelRenderer), "_materialReplacements");
    private static readonly MethodInfo? OfThing = AccessTools.PropertyGetter(typeof(ModelRenderBaseComponent), "ModelHandle");
    // A body is drawn with several models at once (the suit, the head, the helmet), each in a record of its own.
    private static readonly FieldInfo? OfBody = AccessTools.Field(typeof(MultiStrategyRenderComponent), "_registeredStrategies");
    private static readonly FieldInfo? Shown = OfBody?.FieldType.GetElementType() is { } record ? AccessTools.Field(record, "Entity") : null;

    private const int Deep = 4; // parts that hang on parts

    /// <summary>All of them on a ship (not on what is joined to it by a hinge or the like: those are ships of their own) or a person, as of now.</summary>
    /// <param name="wanted">Of which kinds, for blocks and their parts. Of people it is always all: a suit may bring its own visor, say.</param>
    /// <param name="wearing">And of whatever kind, those the game has put such a material on.</param>
    public static List<Drawn> On(Entity who, Func<ResourceHandle, bool> wanted, Func<MaterialDefinition, bool>? wearing = null)
    {
        var found = new List<Drawn>();
        if (who.TryGet<CubeGridComponent>() is { } ship)
            ship.VisitAllBlocksWithComponent<BlockRenderComponent>(block =>
            {
                Block(block.Entity, OfBlock?.GetValue(block), moves: false, wanted, wearing, found);
                Parts(block.Entity, Deep, wanted, wearing, found);
            }, includeSubgrids: false);
        else
        {
            Body(who, found);
            Parts(who, Deep, wanted, wearing, found);
        }
        return found;
    }

    private static void Parts(Entity whole, int deep, Func<ResourceHandle, bool> wanted, Func<MaterialDefinition, bool>? wearing, List<Drawn> found)
    {
        foreach (Entity part in whole.TryGetDirectChilds())
        {
            if (part.TryGet<BlockSubpartRenderComponent>() is { } moving)
                Block(part, OfPart?.GetValue(moving), moves: true, wanted, wearing, found);
            if (part.TryGet<ModelRenderBaseComponent>() is { } thing && thing.RenderModelEntity.IsValid && OfThing?.Invoke(thing, null) is ResourceHandle kind && wanted(kind))
                found.Add(new Drawn(part, thing.RenderModelEntity, kind, true, () => thing.RenderModelEntity));
            Body(part, found);
            if (deep > 1)
                Parts(part, deep - 1, wanted, wearing, found);
        }
    }

    /// <summary>A block, or a moving part of one: it has a second model while something of it is broken.</summary>
    private static void Block(Entity on, object? drawn, bool moves, Func<ResourceHandle, bool> wanted, Func<MaterialDefinition, bool>? wearing, List<Drawn> found)
    {
        if (drawn is not BlockModelRenderer block)
            return;
        if (block.FullRenderModel.IsValid && (wanted(block.CurrentFullModelHandle) || Wears(block, block.CurrentFullModelHandle, wearing)))
            found.Add(new Drawn(on, block.FullRenderModel, block.CurrentFullModelHandle, moves, () => block.FullRenderModel));
        if (block.DamagedRenderModel.IsValid && (wanted(block.CurrentDamagedModelHandle) || Wears(block, block.CurrentDamagedModelHandle, wearing)))
            found.Add(new Drawn(on, block.DamagedRenderModel, block.CurrentDamagedModelHandle, moves, () => block.DamagedRenderModel));
    }

    private static bool Wears(BlockModelRenderer block, ResourceHandle<ModelAsset> kind, Func<MaterialDefinition, bool>? such)
    {
        if (such == null || PutOn?.GetValue(block) is not Dictionary<object, DictionaryReader<ResourceHandle<ModelAsset>, ImmutableArray<MeshPartMaterialPair>>> { Count: > 0 } all)
            return false;
        foreach (var by in all.Values)
            if (by.TryGetValue(kind, out ImmutableArray<MeshPartMaterialPair> parts) && !parts.IsDefault && parts.Any(p => p.Material is { } put && such(put)))
                return true;
        return false;
    }

    private static void Body(Entity who, List<Drawn> found)
    {
        if (who.TryGet<MultiStrategyRenderComponent>() is { } body)
            Body(who, body, found);
    }

    private static void Body(Entity who, MultiStrategyRenderComponent body, List<Drawn> found)
    {
        if (OfBody is not { } records || records.GetValue(body) is not Array all)
            return;
        for (int i = 0; i < all.Length; i++)
        {
            int which = i;
            ModelEntity Now() => records.GetValue(body) is Array now && which < now.Length && Shown?.GetValue(now.GetValue(which)) is ModelEntity model ? model : default;
            if (Now() is { IsValid: true } model)
                found.Add(new Drawn(who, model, default, true, Now));
        }
    }
}
