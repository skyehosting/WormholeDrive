using System.Runtime.CompilerServices;
using HarmonyLib;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Definitions;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.Game2.Simulation.GameSystems.FastTravel;
using Keen.Game2.Simulation.StreamedUI;
using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel.BlockDetails;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.UI;
using Keen.VRage.Library.Utils;
using Keen.VRage.Multiplayer;
using SE2Core;
using WormholeDrive.Game.Client;
using WormholeDrive.Game.Drive;
using WormholeDrive.Game.Server;

namespace WormholeDrive.Game;

/// <summary>
/// Every place the plugin hooks into the game. Each feature checks the game members it needs before anything is patched;
/// one that doesn't match this game build stays off, and the log says what changed.
/// </summary>
[FeatureDeclarations]
internal static class Hooks
{
    public const string HarmonyId = "se2.wormholedrive";
    private const string CameraType = "Keen.Game2.Client.GameSystems.CameraSystems.CameraComponent";

    public static Feature World = null!;
    public static Feature Effects = null!;
    public static Feature Camera = null!;
    public static Feature SpeedLines = null!;
    public static Feature Seamless = null!;
    public static Feature RockOpen = null!;
    public static Feature Outline = null!;
    public static Feature NoMarkers = null!;
    public static Feature LaneMarkers = null!;
    public static Feature Flicker = null!;
    public static Feature MarkerFade = null!;
    public static Feature Details = null!;
    public static Feature Signatures = null!;
    public static Feature Hotbar = null!;
    public static Feature PanelOwner = null!;
    public static Feature Dangers = null!;
    public static Feature PassThrough = null!;
    public static Feature OneWeight = null!;
    public static Feature PartLater = null!;
    public static Feature AtRest = null!;
    public static Feature InOneStep = null!;
    public static Feature SolidInPlace = null!;
    public static Feature StationNetwork = null!;
    public static Feature SaveTrips = null!;
    public static Feature NoFastTravel = null!;
    public static Feature NoFastTravelMap = null!;
    public static Feature EffectsGoIn = null!;
    public static Feature GlassGoesIn = null!;
    public static Feature HullGoesIn = null!;
    public static Feature FliesOn = null!;
    public static Feature HalfShading = null!;
    public static Feature OwnColours = null!;
    public static Feature Successors = null!;
    public static Feature Versions = null!;

    private static readonly ConditionalWeakTable<Session, StrongBox<bool>> Simulates = new();

    /// <summary>Whether a world session simulates (single player, host, dedicated server), from the session's own services.</summary>
    private static bool IsServer(Session session)
    {
        try
        {
            return session.Get<Keen.Game2.Simulation.GameSystems.EntityConfigurators.ServerInfoProvider>()?.IsServer == true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static void Declare()
    {
        World = Feature.Define("Wormholes (server)", f =>
        {
            f.Postfix(typeof(Session), "Update", typeof(Hooks), nameof(AfterSessionUpdate));
            f.NeedMethod("Keen.Game2.Simulation.GameSystems.Physicss.IFindConnectedEntities", "FindConnectedEntities");
            f.NeedMethod("Keen.Game2.Simulation.GameSystems.Physicss.IFindFreeSpace", "TryProbeLargeScaleFreeSpace");
            f.NeedMethod("Keen.VRage.Core.Game.GameSystems.SpaceProbe.ISpaceProbeSystem", "PreloadAsync", pick: m => m.GetParameters() is [{ ParameterType.Name: "BoundingBoxD" }, _]);
            f.NeedMethod("Keen.VRage.Core.Game.Data.EntityTransformFunctions", "Teleport");
            f.NeedProperty("Keen.Game2.Simulation.WorldObjects.CubeBlocks.PowerableBlockComponent", "Enabled");
            f.NeedType("Keen.Game2.Simulation.WorldObjects.CubeBlocks.Movement.GyroscopeComponent");
            // Without its content the block isn't in the game: the game then says so on screen ("features unavailable").
            if (!Feature.Offline)
                f.Need("the block's WormholeContent folder next to the plugin (reinstall the whole WormholeDrive folder)", () => PluginPaths.ContentAdded);
        });
        // The client half is looked up by name: a dedicated server never loads the game's client code.
        Effects = Feature.Define("Wormhole effects (players)", f =>
        {
            f.Postfix(CameraType, "Update", typeof(Hooks), nameof(AfterCameraUpdate));
            f.Prefix(CameraType, "Update", typeof(Hooks), nameof(BeforeCameraUpdate));
            f.NeedMethod(CameraType, "SetNextTransitionNonSmooth");
            f.NeedType("Keen.Game2.Simulation.WorldObjects.Movement.TargetControlData");
            // Not Session.Dispose itself: it has an exception filter Harmony can't rewrite. Dispose calls this on every
            // session component first; those that don't override it run this empty base, so it runs as each world closes.
            f.Postfix(typeof(SessionComponent), "OnBeforeSessionUnloaded", typeof(Hooks), nameof(AfterComponentUnloaded));
            f.NeedMethod("Keen.VRage.Core.Game.Components.SessionComponent", "get_Session");
        });
        Camera = Feature.Define("Steady camera in wormholes (players)", f =>
        {
            f.Postfix("Keen.Game2.Client.GameSystems.PlayerControl.PlayerInput.InputHandlers.CockpitInputHandlerComponent", "CheckVisibility", typeof(Hooks), nameof(SteadySeat));
            f.Postfix("Keen.Game2.Client.GameSystems.CameraSystems.Adapters.CubeGridThirdPersonAdapterComponent", "get_EnableTargetBased", typeof(Hooks), nameof(SteadyView));
        });
        Seamless = Feature.Define("Unbroken picture through wormholes (players)", f =>
        {
            RenderCarryOn.Load();
            f.Prefix(RenderCarryOn.Owner, "SetCameraParameters", typeof(RenderCarryOn), nameof(RenderCarryOn.Before), pick: m => m.GetParameters().Length == 8);
            f.Need("the renderer's view (RenderView)", RenderCarryOn.Found);
        });
        RockOpen = Feature.Define("View from outside the ship through rock (players)", f =>
        {
            const string View = "Keen.Game2.Client.GameSystems.CameraSystems.Modes.ThirdPersonCameraComponent";
            f.Prefix(View, "CameraCollisionDetection", typeof(Hooks), nameof(BeforeViewLooksRound));
            f.Postfix(View, "CameraCollisionDetection", typeof(Hooks), nameof(AfterViewLookedRound));
            f.Postfix("Keen.Game2.Client.GameSystems.CameraSystems.Adapters.CubeGridThirdPersonAdapterComponent", "CanObstructView", typeof(Hooks), nameof(AfterObstructs));
        });
        SpeedLines = Feature.Define("Speed lines in wormholes (players)", f =>
        {
            f.Postfix("Keen.Game2.Client.GameSystems.CameraSystems.CameraMovementEffectsComponent", "OnUpdateCameraMovementEffect", typeof(Hooks), nameof(AfterSpeedLines));
        });
        const string ScreenMarkers = "Keen.Game2.Client.GameSystems.GPS.GPSMarkerRenderSessionComponent";
        NoMarkers = Feature.Define("No markers in the tunnel (players)", f =>
            f.Prefix(ScreenMarkers, "DrawHUDMarkers", typeof(Hooks), nameof(DrawsMarkers)));
        // Off, the markers still go and come back at the horizons, only at once instead of fading.
        MarkerFade = Feature.Define("Markers fade at the horizons (players)", f =>
        {
            f.Postfix(ScreenMarkers, "DrawHUDMarkers", typeof(Hooks), nameof(DrewMarkers));
            f.Prefix("Keen.Game2.Client.GameSystems.GPS.GPSMarkerHelpers", "DisplayMarker", typeof(Client.Markers), nameof(Client.Markers.SeeThrough));
        }, NoMarkers);
        LaneMarkers = Feature.Define("No markers of ships in wormhole lanes (players)", f =>
            f.Prefix("Keen.Game2.Client.GameSystems.GPS.GPSMarkerHelpers", "DisplayMarker", typeof(Client.Markers), nameof(Client.Markers.NotInLanes)));
        Flicker = Feature.Define("Ship lights flicker as a wormhole tears open (players)", f =>
        {
            foreach (string light in new[] { "PointLightEntity", "SpotLightEntity", "AreaLightEntity", "CapsuleLightEntity" })
                f.Prefix("Keen.VRage.Render.Contracts." + light, "SetParameters", typeof(Client.ShipLights), nameof(Client.ShipLights.Dim), allOverloads: true);
            f.NeedMethod("Keen.Game2.Client.WorldObjects.Shared.Render.Lights.LightRenderComponent", "UpdateLight");
            f.NeedProperty("Keen.Game2.Client.WorldObjects.Shared.Render.Lights.LightRenderComponent", "HasLight");
        });
        Outline = Feature.Define("Outline of where a station gate opens (players)", f =>
        {
            const string Lines = "Keen.Game2.Client.GameSystems.UI3D.UI3DSessionComponent";
            f.Postfix(Lines, "UpdateTransform", typeof(Hooks), nameof(AfterLinesReady));
            f.NeedMethod("Keen.Game2.Client.GameSystems.UI3D.UI3DDefaultRendering", "DrawSensorField");
        });
        Details = Feature.Define("What a drive needs, beside its panel (players)", f =>
        {
            const string Views = "Keen.Game2.Client.UI.TerminalScreen.ControlPanel.BlockDetails.";
            f.Postfix(Views + "BlockDetailViewLocator", "Build", typeof(Hooks), nameof(AfterDetailsBuilt));
            f.NeedType(Views + "BlockStatusViewLocator");
        });
        Signatures = Feature.Define("Known signatures, in a drive's panel (players)", f =>
            f.Postfix("Keen.Game2.Client.UI.TerminalScreen.ControlPanel.PropertyElements.TerminalPropertyElementSelector", "Build", typeof(Hooks), nameof(AfterRowBuilt)));
        // Nothing is patched for these: they only say in the log if the game no longer has what they need.
        StationNetwork = Feature.Define("Prebuilt station gates (server)", f =>
        {
            f.NeedType("Keen.Game2.Simulation.GameSystems.FastTravel.FastTravelSessionComponent");
            f.NeedType("Keen.Game2.Simulation.GameSystems.FastTravel.FastTravelFieldComponent");
            f.NeedType("Keen.Game2.Simulation.WorldObjects.SafeZones.SafeZoneComponent");
            f.NeedProperty("Keen.Game2.Simulation.GameSystems.FastTravel.FastTravelSessionComponent", "Fields");
            f.NeedProperty("Keen.Game2.Simulation.GameSystems.FastTravel.FastTravelFieldComponent", "Destinations");
            f.NeedProperty("Keen.Game2.Simulation.GameSystems.FastTravel.FastTravelFieldComponent", "Name");
            f.NeedProperty("Keen.Game2.Simulation.WorldObjects.SafeZones.SafeZoneComponent", "WorldArea");
        });
        SaveTrips = Feature.Define("Trips kept in the world save (server)", f =>
        {
            f.Postfix("Keen.Game2.Game.GameComponents.GameWorldBuilder", "CreateBaseGame", typeof(WormholeDrive.Game.Server.TripSave), nameof(WormholeDrive.Game.Server.TripSave.AfterBaseGame));
            f.NeedType("Keen.Game2.Simulation.RuntimeSystems.Saves.IWorldSessionSaveGameListener");
            f.NeedProperty("Keen.Game2.Game.SessionComponents.WorldSessionComponent", "OwnedSession");
        });
        Dangers = Feature.Define("Cut ships and warheads (server)", f =>
        {
            f.NeedMethod("Keen.Game2.Simulation.WorldObjects.Weapons.ExplosiveBlockComponent", "DestroyAndExplode");
            f.NeedMethod("Keen.Game2.Simulation.WorldObjects.CubeGrids.CubeGridComponent", "RemoveBlock");
        });
        // Off, whoever passes still goes through rock, ships and people, but not through trees (PassLayers.Of).
        PassThrough = Feature.Define("Passing through whatever stands behind an opening", f =>
        {
            f.Prefix("Keen.VRage.Physics.Havok.Layers.LayerInteractionHandler", ".ctor", typeof(Hooks), nameof(BeforeLayerTable));
            f.Need("the list of layers (EntityLayerConfiguration)", () => PassLayers.Possible);
        });
        // Off, a ship docked to another can sit metres away from it for a whole ride.
        OneWeight = Feature.Define("Docked ships jump as one body", f =>
        {
            f.Prefix("Keen.VRage.Physics.Havok.MotionSharing.MultiEntitySharedMotionSessionComponent", "ProcessSharedMotionTypeChanges", typeof(Hooks), nameof(BeforeJoined), args: Type.EmptyTypes);
            f.NeedField("Keen.VRage.Physics.Havok.MotionSharing.MultiEntitySharedMotionSessionComponent", "_bodyMotionTypeChanges");
            f.Need("who is joined to others (SharedMotionData)", () => JoinOnArrival.Possible);
            f.Postfix("Keen.VRage.Physics.Havok.MotionSharing.MultiEntitySharedMotionSessionComponent", "ComputeGroupMassProperties", typeof(Hooks), nameof(AfterWeighed));
            f.NeedProperty(typeof(SessionComponent), "Session");
        });
        // Off, a ship from which something undocks in the very step of its jump is solid metres beside where it is seen from then on.
        PartLater = Feature.Define("Ships that undock as they jump are taken apart once they are there", f =>
        {
            f.Prefix("Keen.VRage.Physics.Havok.Constraints.HavokSharedMotionConstraintManager", "Process", typeof(Hooks), nameof(BeforeParted), args: Type.EmptyTypes);
            f.NeedField("Keen.VRage.Physics.Havok.Constraints.HavokSharedMotionConstraintManager", "_multiEntity");
            f.NeedField("Keen.VRage.Physics.Havok.Constraints.HavokSharedMotionConstraintManager", "_pendingRemovals");
            f.NeedProperty(typeof(SessionComponent), "Session");
        });
        AtRest = Feature.Define("Nothing flies past its place as it jumps (players)", f =>
        {
            f.Prefix("Keen.VRage.Physics.Havok.HavokSessionComponent", "CollectDataForTransformDrivenKinematicBodies", typeof(Hooks), nameof(BeforeSteered));
            f.Postfix("Keen.VRage.Physics.Havok.HavokSessionComponent", "CollectDataForTransformDrivenKinematicBodies", typeof(Hooks), nameof(AfterSteered));
            f.NeedProperty(typeof(SessionComponent), "Session");
            f.NeedField("Keen.VRage.Physics.Havok.BodyProxy", "World");
            f.Need("the way to read and set where a body is", () => JumpPlacing.Possible);
        });
        // Off, a ship docked to another can sit metres away from it from a jump on, if word of the jump of one came some steps after that of the other.
        InOneStep = Feature.Define("Docked ships jump in one step (players)", f =>
        {
            f.Prefix("Keen.VRage.Game.Multiplayer.MotionStateApplicationSystem", "EvaluateMotionState", typeof(Hooks), nameof(BeforePlaced));
            f.NeedProperty(typeof(SessionComponent), "Session");
            f.NeedField("Keen.VRage.Physics.Havok.MotionSharing.SharedMotionData", "GroupIndex");
            f.NeedField("Keen.VRage.Physics.Havok.MotionSharing.MultiEntitySharedMotionSessionComponent", "_groups");
            f.NeedField("Keen.VRage.Physics.Havok.MotionSharing.MultiEntitySharedMotionGroupInfo", "Bodies");
            f.NeedProperty("Keen.VRage.Physics.Havok.HavokSessionComponent", "SharedMotion");
        });
        // Off, a part of a ship that is built or changes shape in flight can stay solid beside where it is seen, and all of them after a jump:
        // then its ports can't be used.
        SolidInPlace = Feature.Define("Parts of a moving ship are solid where they are seen", f =>
        {
            f.Postfix(SectionPlaces.Owner, SectionPlaces.Makes, typeof(Hooks), nameof(AfterPartsMade));
            f.Need("the way to move a part of a ship's body", () => SectionPlaces.Possible);
            f.Need("the way to have a ship's parts looked at", () => PartsAfterJump.Possible);
        });
        Hotbar = Feature.Define("Wormhole drive hotbar actions", f =>
            f.Postfix("Keen.Game2.Simulation.WorldObjects.CubeBlocks.Toolbar.BlockToolbarServerComponent", "TryGetDetailModelType", typeof(Hooks), nameof(FindPanel)));
        // Off, a panel somebody left open goes on working after the drive's owner has taken the share back.
        PanelOwner = Feature.Define("Rights to a drive whose panel stays open (server)", f =>
            f.Postfix(typeof(StreamedBaseSessionComponent), "Replicate", typeof(Hooks), nameof(AfterPanelOpened)));
        NoFastTravel = Feature.Define("Station fast travel off (server)", f =>
            f.Postfix(typeof(FastTravelServerSessionComponent), "IsValidDestination", typeof(Hooks), nameof(RefuseFastTravel)));
        NoFastTravelMap = Feature.Define("Station fast travel off (map)", f =>
            f.Prefix("Keen.Game2.Client.GameSystems.FastTravel.FastTravelClientSessionComponent", "IsValidDestination", typeof(Hooks), nameof(NoDestination)));
        // Where on a ship the game hangs a flame or a fire it tells only its renderer: it is noted here as the game starts one (every
        // effect it starts comes by this one place), so that those on a ship going through an opening can be hidden with it.
        EffectsGoIn = Feature.Define("Flames, fire and smoke go into a wormhole with their ship (players)", f =>
        {
            const string Particles = "Keen.VRage.Game.Client.Effects.Components.";
            if (!PluginPaths.DedicatedServer && AccessTools.TypeByName(Particles + "ParticleEffectsSessionComponent") == null)
                System.Reflection.Assembly.Load("VRage.Game.Client"); // (it may not be loaded yet as the hooks are set)
            f.Postfix(Particles + "ParticleEffectsSessionComponent", "SpawnEffectWithBudget", typeof(Hooks), nameof(AfterEffectStarted));
            f.NeedField(Particles + "ParticleEffectHandle", "_ignoreRootOrientation");
        }, Effects);
        // Windows and visors are cut off at the opening by a shader of ours in place of the game's (Game/Effects/CutGlass.cs), given to
        // the models that Game/Client/DrawnModels.cs finds. Nothing is patched for it: this says in the log what of it is no longer there.
        GlassGoesIn = Feature.Define("Windows and visors go into a wormhole with their ship (players)", f =>
        {
            RenderCarryOn.Load();
            const string Blocks = "Keen.Game2.Client.WorldObjects.CubeBlocks.Render.", Bodies = "Keen.Game2.Client.GameSystems.Render.MultiStrategyRenderComponent", Materials = "Keen.VRage.Render12.SceneSystem.Materials.";
            f.NeedField(Blocks + "BlockRenderComponent", "_renderer");
            f.NeedField(Blocks + "BlockSubpartRenderComponent", "_renderer");
            f.NeedField(f.NeedField(Bodies, "_registeredStrategies")?.FieldType.GetElementType(), "Entity");
            f.NeedField("Keen.VRage.Render12.Core.CoreSystems", "Materials");
            f.NeedMethod(Materials + "MaterialsManager", "GetMaterialStateHandle");
            f.NeedProperty(Materials + "MaterialStateHandle", "IsCompiled");
            f.NeedProperty(Materials + "MaterialStateHandle", "IsValid");
        }, Effects);
        // The blocks and the pieces of armour that have gone in whole are left out of the picture (Game/Client/PassingHull.cs): the same.
        HullGoesIn = Feature.Define("What has gone into a wormhole is left out of the picture (players)", f =>
        {
            f.NeedField(f.NeedField("Keen.Game2.Client.WorldObjects.CubeGrids.ArmorRenderComponent", "_sectorUpdateRecords")?.FieldType.GetGenericArguments().LastOrDefault(), "RenderSector");
            f.NeedField("Keen.Game2.Client.WorldObjects.CubeBlocks.Render.BlockRenderComponent", "_renderer");
        }, Effects);
        // The tunnel at half the shading (Game/Client/HalfShading.cs): hooked only once a player asks for it or their card needs it. This says in the log whether it could be.
        HalfShading = Feature.Define("The tunnel can be drawn at half the shading, if asked for or needed (players)", f =>
        {
            RenderCarryOn.Load();
            const string Core = "Keen.VRage.Render12.Core.";
            f.NeedMethod(TunnelDraw.Job, TunnelDraw.Draws);
            f.NeedMethod(TunnelDraw.Job, TunnelDraw.Draw);
            f.NeedProperty(f.NeedField(Core + "CoreSystems", "DeviceWrap")?.FieldType, "D3DDevice");
            f.Need("the renderer's draw of each material (GeometryPassJob)", TunnelDraw.Found);
        }, Effects, Seamless);
        // Ships that are taken in just ahead of the player, or just behind, are drawn flying on (Game/Client/ShipsFlyOn.cs): their places are told
        // the renderer last of all, as the game closes a frame. (That method holds a lock, so it is never folded into another, where no hook would
        // reach it; the game's own telling of places is.)
        FliesOn = Feature.Define("Ships fly on through wormholes (players)", f =>
        {
            const string Frame = "Keen.VRage.Render.FrameData.UpdateData";
            if (!PluginPaths.DedicatedServer && AccessTools.TypeByName(Frame) == null)
                System.Reflection.Assembly.Load("VRage.Render"); // (it may not be loaded yet as the hooks are set)
            f.Prefix(Frame, "CommitUpdateFrame", typeof(Hooks), nameof(BeforeFrameEnds));
            f.NeedProperty("Keen.VRage.Game.Client.Render.RootEntityRenderComponent", "RenderRootEntity");
        }, Effects);
        // Nothing is patched for this one: the game asks BlockSwap by itself for each save it reads. What it goes by has to be there.
        int listed = Rules.BlockSuccessors.All.Count;
        Successors = Feature.Define($"Blocks that were replaced ({(listed == 0 ? "none so far" : $"{listed} listed")})", f =>
        {
            f.NeedMethod("Keen.VRage.Library.Serialization.Migrations.CompositeMigrationsContext", "GetDataMigrations");
            foreach (string gone in SuccessorReader.Missing())
                f.Need($"{gone} in what a save keeps", () => false);
        });
        // Off, a drive can't be built between a player and a server of which only one has a storage for ice in it, and a world in which such a one was projected may not load.
        Versions = Feature.Define("Drives of versions with and without a storage for ice", f =>
        {
            const string Stories = "Keen.Game2.Simulation.GameSystems.BlockPlacement.BlockPlacerNetworkStories", Read = "Keen.VRage.DCS.ObjectBuilders.EntityObjectBuilderObjectBuilder+Serializer";
            foreach (string read in new[] { "DeserializeInto", "DeserializeIntoSlow" })
                f.Postfix(Read, read, typeof(OtherVersions), "Arrived", pick: m => m.GetParameters() is [{ ParameterType.Name: "BinaryDeserializationContext&" }, { ParameterType.Name: "EntityObjectBuilderObjectBuilder&" }, _]);
            f.Prefix(Stories, "PlaceStandalone", typeof(OtherVersions), "PlacedAlone");
            f.Prefix(Stories, "PlaceOnGrid", typeof(OtherVersions), "PlacedOnGrid");
            f.Prefix(Stories, "PlaceOnProjection", typeof(OtherVersions), "PlacedOnProjection");
            f.Prefix(typeof(Keen.VRage.DCS.Serialization.EOBUpdateContext), "PrepareMigrations", typeof(OtherVersions), "BeforeSave");
            f.Prefix(typeof(Keen.VRage.DCS.Serialization.EOBUpdateContext), "Migrate", typeof(OtherVersions), "BeforeBlock");
        });
        // Off, a drive is placed in the palette's colour like any other block.
        OwnColours = Feature.Define("Our drives are placed in their own colours (players)", f =>
        {
            const string Placing = "Keen.Game2.Client.GameSystems.BlockPlacement.BlockPlacer.", Placer = Placing + "BlockPlacerEntityComponent";
            f.Prefix(Placer, "LoadBlock", typeof(PlacedColour), "Taken");
            f.Prefix(Placer, "OnPlacerDataChanged", typeof(PlacedColour), "OtherColour");
            f.Postfix("Keen.Game2.Client.UI.BlockPlacement.BlockColorMenuScreenViewModel", "SelectionChanged", typeof(PlacedColour), "SameColour");
            f.Prefix(Placer, "LoadUpdatedBlockToPreview", typeof(PlacedColour), "Loads");
            f.Postfix(Placer, "LoadUpdatedBlockToPreview", typeof(PlacedColour), "Loaded");
            f.Prefix(Placing + "ActiveBundleData", ".ctor", typeof(PlacedColour), "OnShip");
            f.Prefix(Placer, "Build", typeof(PlacedColour), "Builds");
            f.Postfix(Placer, "Build", typeof(PlacedColour), "Built");
            f.Prefix("Keen.Game2.Simulation.GameSystems.BlockPlacement.BlockPlacerNetworkStories", "PlaceStandalone", typeof(PlacedColour), "OnItsOwn");
        });
    }

    private static void BeforeFrameEnds() => FliesOn.Run(ClientHooks.FrameEnds);

    /// <summary>After each world session's update. Only the one that simulates (single player, host, dedicated) runs wormholes.</summary>
    private static void AfterSessionUpdate(Session __instance) => World.Run(() =>
    {
        if (Simulates.GetValue(__instance, s => new StrongBox<bool>(IsServer(s))).Value)
            WormholeServer.Update(__instance);
        else
        {
            DockedReplica.Tick(__instance);
            SolidInPlace.Run(() => PartsAfterJump.Tick(__instance));
        }
    });

    /// <summary>As a world's physics starts, just before it reads which layers touch.</summary>
    private static void BeforeLayerTable(Keen.VRage.Core.Game.Definitions.EntityLayerConfiguration configuration) => PassLayers.Add(configuration);

    private static bool BeforeJoined(SessionComponent __instance, in Keen.VRage.Library.Memory.Set<Keen.VRage.DCS.Accessors.DEntity> ____bodyMotionTypeChanges) => !JoinOnArrival.Waits(__instance, in ____bodyMotionTypeChanges);

    private static bool BeforeParted(SessionComponent ____multiEntity, Keen.VRage.Library.Memory.Buffer<(Keen.VRage.DCS.Accessors.DEntity A, Keen.VRage.DCS.Accessors.DEntity B)> ____pendingRemovals) =>
        ____pendingRemovals.Count == 0 || !PartLater.Run(() => PartOnArrival.Waits(____multiEntity, ____pendingRemovals), false);

    private static void AfterWeighed(SessionComponent __instance, in Keen.VRage.Library.Memory.Set<Keen.VRage.DCS.Accessors.DEntity> bodies, ref WorldTransform referenceTransform) =>
        GroupWeight.Weighed(__instance, in bodies, ref referenceTransform);

    private static bool BeforePlaced(Keen.VRage.DCS.Accessors.DEntity entity, in Keen.VRage.Game.Multiplayer.MotionHistory history, Keen.VRage.DCS.Accessors.Writable<WorldTransform> transform,
        Keen.VRage.DCS.Accessors.ReadOnlyEntityData<Keen.VRage.Game.Multiplayer.MotionHistory> histories, Keen.VRage.DCS.Accessors.ReadOnlyEntityData<Keen.VRage.Game.Multiplayer.MotionParent> parents, SessionComponent interpolation) =>
        !JumpTogether.Waits(interpolation, entity, transform.Value.Position, in history, in histories, in parents);

    private static void BeforeSteered(Keen.VRage.DCS.Accessors.DEntity body, in WorldTransform wt, SessionComponent havokSessionComponent, out bool __state) =>
        __state = JumpPlacing.Jumps(havokSessionComponent, body, in wt);

    private static void AfterSteered(Keen.VRage.DCS.Accessors.DEntity body, in WorldTransform wt, SessionComponent havokSessionComponent, bool __state)
    {
        if (!__state)
            return;
        JumpPlacing.Rest(havokSessionComponent, body, in wt);
        Jumped(havokSessionComponent, body);
    }

    private static void Jumped(SessionComponent physics, Keen.VRage.DCS.Accessors.DEntity body) => SolidInPlace.Run(() => PartsAfterJump.Note(physics, body));

    private static void AfterPartsMade(object __instance) => SolidInPlace.Run(() => SectionPlaces.Made(__instance));

    private static void AfterCameraUpdate(object __instance) => Effects.Run(() => ClientHooks.Frame(__instance));

    private static void BeforeCameraUpdate(object __instance) => Effects.Run(() => ClientHooks.Before(__instance));

    private static void AfterDetailsBuilt(object __instance, object? data, ref object? __result)
    {
        object? made = __result;
        if (made == null)
            Details.Run(() => made = ClientHooks.Details(__instance, data));
        __result = made;
    }

    private static void AfterRowBuilt(object? param, ref object __result)
    {
        object? made = null;
        Signatures.Run(() => made = ClientHooks.Row(param));
        __result = made ?? __result;
    }

    /// <summary>Before the game draws the markers on the screen: they are left out while the player is in a wormhole.</summary>
    /// <returns>Whether the game goes on to draw them.</returns>
    private static bool DrawsMarkers() => NoMarkers?.On != true || ClientHooks.MarkersShow(MarkerFade?.On == true);

    /// <summary>After the game drew the markers on the screen (or left them out).</summary>
    private static void DrewMarkers() => ClientHooks.MarkersDrawn();

    private static void AfterLinesReady(object __instance) => Outline.Run(() => ClientHooks.Lines(__instance));

    private static void SteadySeat(object __instance, ref bool __result) => __result = Client.CameraMode.SeatSteers(__instance, __result);

    private static void SteadyView(object __instance, ref bool __result) => __result = Client.CameraMode.ViewFollows(__instance, __result);

    /// <summary>For this one look round, rock is nothing to it (<see cref="Client.Rocks.Through"/>).</summary>
    private static void BeforeViewLooksRound(ref EntityLayerFilter ____filterForObstacles, ref EntityLayerFilter ____filterInsideVolume, EntityLayerConfiguration ____entityLayerConfiguration,
        out (EntityLayerFilter Round, EntityLayerFilter Inside)? __state)
    {
        __state = null;
        if (RockOpen?.On != true || !ClientHooks.ThroughRock())
            return;
        __state = (____filterForObstacles, ____filterInsideVolume);
        ____filterForObstacles = EntityLayerFilter.GetWithExcludedLayers(____filterForObstacles, ____entityLayerConfiguration, StringId.Get("Voxels"));
        ____filterInsideVolume = EntityLayerFilter.Empty;
    }

    private static void AfterViewLookedRound(ref EntityLayerFilter ____filterForObstacles, ref EntityLayerFilter ____filterInsideVolume, (EntityLayerFilter Round, EntityLayerFilter Inside)? __state)
    {
        if (__state is { } was)
            (____filterForObstacles, ____filterInsideVolume) = was;
    }

    /// <summary>Nor is a ship or a station behind the opening in the way of the view: the ship goes right through it.</summary>
    private static void AfterObstructs(Keen.VRage.DCS.Accessors.DEntity entity, ref bool __result) => __result = __result && (RockOpen?.On != true || !ClientHooks.FlownThrough(entity));

    private static void AfterSpeedLines(object? ____movementEffectHandle) => SpeedLines.Run(() => ClientHooks.SpeedLines(____movementEffectHandle));

    /// <summary>
    /// As the game starts a spark, a flame or a puff of smoke, on whichever thread: where it hangs, if it hangs on something
    /// (<see cref="Client.EffectPlaces"/>). Called very often, so it does next to nothing, and nothing at all for what hangs on nothing.
    /// </summary>
    private static void AfterEffectStarted(object? __result, RelativeTransform localTransform, bool isRootless)
    {
        if (__result != null && !isRootless && EffectsGoIn?.On == true)
            ClientHooks.EffectStarted(__result, localTransform);
    }

    private static readonly Func<SessionComponent, Session?>? SessionOf = FindSessionOf();

    /// <summary>(Without throwing: a changed getter costs only the clean-up as a world closes, not every feature.)</summary>
    private static Func<SessionComponent, Session?>? FindSessionOf()
    {
        try
        {
            return AccessTools.PropertyGetter(typeof(SessionComponent), "Session")?.CreateDelegate<Func<SessionComponent, Session?>>();
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>As a world session starts closing, so what was drawn for it is let go while the renderer still knows it.</summary>
    private static void AfterComponentUnloaded(SessionComponent __instance)
    {
        try
        {
            if (Effects?.On == true && SessionOf?.Invoke(__instance) is { } session)
                ClientHooks.Unload(session);
        }
        catch (Exception ex)
        {
            Log.Write($"Wormhole effects not cleaned up: {ex.Message}");
        }
    }

    /// <summary>
    /// Finds the panel behind a hotbar action, for every block in the game and not only ours. The game asks
    /// Type.GetType(name), which looks in the assembly of the method that asks. Hooked, that method runs from Harmony's
    /// own code, so the question finds nothing any more: the game's panels have to be looked up here in its place.
    /// </summary>
    private static void FindPanel(string detailModel, ref Type? __result)
    {
        if (__result != null || string.IsNullOrEmpty(detailModel))
            return;
        Type? found = typeof(BlockDetailModel).Assembly.GetType(detailModel) ?? typeof(WormholeDriveDetailModel).Assembly.GetType(detailModel);
        if (found?.IsAssignableTo(typeof(BlockDetailModel)) == true)
            __result = found;
    }

    /// <summary>The game has a panel, any block's, for one player.</summary>
    internal static void AfterPanelOpened(ObservableObject model, ClientId client) => PanelOwner.Run(() =>
    {
        if (model is WormholeDriveDetailModelServer panel)
            PanelRights.Opened(panel, client);
    });

    /// <summary>The server's own answer to whether a ship may travel somewhere: not between two stations that have a gate for it (<see cref="Rules.FastTravelRule"/>).</summary>
    private static void RefuseFastTravel(FastTravelSessionComponent __instance, Keen.VRage.Library.Mathematics.OrientedBoundingBoxD box, FastTravelFieldComponent destination, ref bool __result)
    {
        if (!__result || !ConfigFile.Live.ReplaceFastTravel)
            return;
        __result = false;
        foreach (FastTravelFieldComponent field in __instance.Fields)
            if (field.Destinations.Contains(destination.Name) && field.Contains(in box))
                __result |= !Rules.FastTravelRule.Refused(true, ServerRules.Gated, field.Name, destination.Name);
    }

    private static bool NoDestination(FastTravelFieldComponent destination, FastTravelFieldComponent? ____containingField, ref bool __result)
    {
        if (!ServerRules.NoFastTravel(____containingField?.Name, destination?.Name))
            return true;
        __result = false;
        return false;
    }
}
