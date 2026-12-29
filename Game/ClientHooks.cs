using Keen.VRage.Core.Game.Systems;

namespace WormholeDrive.Game;

/// <summary>The only way into the client code, kept in its own class so a dedicated server never compiles a call into it.</summary>
internal static class ClientHooks
{
    /// <summary>Our details for a drive, where the game has no view of its own for them.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static object? Details(object locator, object? about) =>
        about is Drive.WormholeDriveDetailModel && locator is Keen.Game2.Client.UI.TerminalScreen.ControlPanel.BlockDetails.BlockStatusViewLocator ? Client.DriveStatusView.Create(about) : null;

    /// <summary>Our own row in the middle of a drive's panel, where one of the game's would stand. Null: the game's stands.</summary>
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static object? Row(object? row) => Client.PlacesRow.Create(row) ?? Client.DriveButtonsRow.Create(row);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Frame(object camera) => Client.WormholeClient.Frame((Keen.Game2.Client.GameSystems.CameraSystems.CameraComponent)camera);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Before(object camera) => Client.WormholeClient.Before((Keen.Game2.Client.GameSystems.CameraSystems.CameraComponent)camera);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Lines(object lines) => Client.GateOutline.Draw((Keen.Game2.Client.GameSystems.UI3D.UI3DSessionComponent)lines);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void SpeedLines(object? effect) => Client.WormholeClient.SpeedLines(effect);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool MarkersShow(bool fades) => Client.Markers.Begin(fades);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void MarkersDrawn() => Client.Markers.End();

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void EffectStarted(object effect, Keen.VRage.Core.RelativeTransform onIt) =>
        Client.EffectPlaces.Note((Keen.VRage.Game.Client.Effects.Components.ParticleEffectHandle)effect, onIt);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool ThroughRock() => Client.Rocks.Through;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static bool FlownThrough(Keen.VRage.DCS.Accessors.DEntity who) => Client.WhoPasses.FlownThrough.Contains(who);

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void FrameEnds() => Client.DrawnPlaces.FrameEnds();

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Unload(Session session) => Client.WormholeClient.Unload(session);
}
