using System.Runtime.CompilerServices;
using HarmonyLib;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Definitions;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.Game2.Simulation.GameSystems.FastTravel;
using Keen.Game2.Simulation.StreamedUI.Terminal.ControlPanel.BlockDetails;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Library.Utils;
using SE2Core;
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
    public static Feature Hotbar = null!;
    public static Feature Dangers = null!;
    public static Feature PassThrough = null!;
    public static Feature StationNetwork = null!;
    public static Feature SaveTrips = null!;
    public static Feature NoFastTravel = null!;
    public static Feature NoFastTravelMap = null!;
    public static Feature EffectsGoIn = null!;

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
        Hotbar = Feature.Define("Wormhole drive hotbar actions", f =>
            f.Postfix("Keen.Game2.Simulation.WorldObjects.CubeBlocks.Toolbar.BlockToolbarServerComponent", "TryGetDetailModelType", typeof(Hooks), nameof(FindPanel)));
        NoFastTravel = Feature.Define("Station fast travel off (server)", f =>
            f.Postfix(typeof(FastTravelServerSessionComponent), "ValidateOperation", typeof(Hooks), nameof(RefuseFastTravel)));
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
    }

    /// <summary>After each world session's update. Only the one that simulates (single player, host, dedicated) runs wormholes.</summary>
    private static void AfterSessionUpdate(Session __instance) => World.Run(() =>
    {
        if (Simulates.GetValue(__instance, s => new StrongBox<bool>(IsServer(s))).Value)
            WormholeServer.Update(__instance);
        else
            DockedReplica.Tick(__instance);
    });

    /// <summary>As a world's physics starts, just before it reads which layers touch.</summary>
    private static void BeforeLayerTable(Keen.VRage.Core.Game.Definitions.EntityLayerConfiguration configuration) => PassLayers.Add(configuration);

    private static void AfterCameraUpdate(object __instance) => Effects.Run(() => ClientHooks.Frame(__instance));

    private static void BeforeCameraUpdate(object __instance) => Effects.Run(() => ClientHooks.Before(__instance));

    private static void AfterDetailsBuilt(object __instance, object? data, ref object? __result)
    {
        object? made = __result;
        if (made == null)
            Details.Run(() => made = ClientHooks.Details(__instance, data));
        __result = made;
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

    private static void RefuseFastTravel(FastTravelOperation operation)
    {
        if (ConfigFile.Live.ReplaceFastTravel && operation.Result == FastTravelResult.Validated)
            operation.Result = FastTravelResult.InvalidDestination;
    }

    private static bool NoDestination(ref bool __result)
    {
        if (!ServerRules.ReplaceFastTravel)
            return true;
        __result = false;
        return false;
    }
}
