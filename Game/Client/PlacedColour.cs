using System.ComponentModel;
using HarmonyLib;
using Keen.Game2.Client.GameSystems.BlockPlacement.BlockPlacer;
using Keen.Game2.Client.UI.Library.Controls.RadialMenu;
using Keen.Game2.Simulation.GameSystems.BlockPlacement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer.Utils;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// A drive with a model of our own is placed in the colour it looks designed in (<see cref="ShipColours"/>), and so its preview. The game would give it the
/// palette's, a blue at first. Once the player picks a colour while they hold it, it takes that one, in every size they turn to; the next block they take begins anew. What is
/// pasted keeps its colours. The hooks of the game's placer are here; those of them that are private stand where the game can't have folded them into another.
/// </summary>
internal static class PlacedColour
{
    private static readonly WeakReference<BlockPlacerEntityComponent?> Placer = new(null); // the one that holds a block now; a world that was left must not live on by it
    private static bool _picked, _loading, _building;

    /// <summary>A block is taken in hand, or another size of the one that is held (the game keeps its tile until the player lets go of it).</summary>
    private static void Taken(BlockPlacerEntityComponent __instance, object tile, object? ____selectedBlockToolbarTile)
    {
        Placer.SetTarget(__instance);
        if (!ReferenceEquals(tile, ____selectedBlockToolbarTile))
            _picked = false;
    }

    /// <summary>The game loads the block anew by itself once another colour is picked.</summary>
    private static void OtherColour(object? sender, PropertyChangedEventArgs e) => _picked |= sender is BlockPlacerPerPlayerData && e.PropertyName == nameof(BlockPlacerPerPlayerData.PaletteIndex);

    /// <summary>The colour that was the palette's already was picked: for the game nothing has changed then.</summary>
    private static void SameColour(BaseRadialMenuPanel? panel) => Hooks.OwnColours.Run(() =>
    {
        if (_picked || panel is not ColorRadialMenuPanel || !Placer.TryGetTarget(out var placer) || placer.IsPasteMode)
            return;
        if (placer.ActivePrefab?.Definition is not { } held || ColourOf(held) == null)
            return;
        _picked = true;
        AccessTools.Method(typeof(BlockPlacerEntityComponent), "LoadUpdatedBlockToPreview").Invoke(placer, [false]);
    });

    private static void Loads() => _loading = true;

    private static void Loaded() => _loading = false;

    /// <summary>What the preview shows, and what is built onto a ship.</summary>
    private static void OnShip(BlockPlacerEntityBundle bundle, object? origin)
    {
        if (_loading && origin == null)
            Give(bundle.Bundle);
    }

    private static void Builds(BlockPlacerEntityComponent __instance) => _building = !__instance.IsPasteMode;

    private static void Built() => _building = false;

    /// <summary>What a new ship begins with: the game has just given it the palette's colour once more.</summary>
    private static void OnItsOwn(Detached<EntityBundle> detachedBundle)
    {
        if (_building)
            Give(detachedBundle.Value);
    }

    private static void Give(EntityBundle bundle) => Hooks.OwnColours.Run(() =>
    {
        if (!_picked)
            for (int i = bundle.Roots; i < bundle.Builders.Count; i++)
                if (ColourOf(bundle.Builders[i].Definition<CubeBlockComponent, CubeBlockDefinition>()) is { } own)
                    bundle.Builders[i].OB<CubeBlockComponent, CubeBlockObjectBuilder>().Color = own;
    });

    private static ColorHSV? ColourOf(CubeBlockDefinition block) =>
        WormholeDriveComponent.SizeOf(block.Guid) is { } size && ShipColours.Own.TryGetValue(size, out var own) ? own : null;
}
