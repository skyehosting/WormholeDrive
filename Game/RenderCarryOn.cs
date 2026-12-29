using System.Reflection;
using HarmonyLib;
using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Game;

/// <summary>
/// Lets the renderer carry on as a view goes through a wormhole with its ship. It knows how each thing moved against the view by
/// where both were a frame ago, which holds across any distance as long as they jump together. Only what it reckons from the
/// view's own speed would go wrong (particles, bounced light, levels of detail: the ship seems to do billions of m/s), so that
/// speed is put right here. Runs on the renderer's thread, once a frame.
/// </summary>
internal static class RenderCarryOn
{
    public const string Owner = "Keen.VRage.Render12.Core.Systems.SettingsManager";
    private const double Far = 10_000;

    private static FieldInfo? _view, _last, _lastWithCuts;
    private static Vector3D _was, _step;

    /// <summary>To be done once by the renderer's own thread, between two pictures; it sees to its own errors. Null nearly always.</summary>
    public static volatile Action? Once;

    /// <summary>The renderer's code may not be loaded yet when the hooks are set. Never on a dedicated server, which has no use for it.</summary>
    public static void Load()
    {
        if (!PluginPaths.DedicatedServer && AccessTools.TypeByName(Owner) == null)
            Assembly.Load("VRage.Render12");
    }

    /// <summary>Whether the parts of the renderer this sets are there.</summary>
    public static bool Found()
    {
        _view = AccessTools.Field(AccessTools.TypeByName(Owner), "_renderView");
        _last = _view == null ? null : AccessTools.Field(_view.FieldType, "<LastFrameCameraPosition>k__BackingField");
        _lastWithCuts = _view == null ? null : AccessTools.Field(_view.FieldType, "<LastFrameCameraPositionWithCuts>k__BackingField");
        return _last?.FieldType == typeof(Vector3D) && _lastWithCuts?.FieldType == typeof(Vector3D);
    }

    /// <summary>Before the renderer takes over where the view is.</summary>
    public static void Before(object __instance, in WorldTransform __0, bool __6)
    {
        if (Once is { } todo)
        {
            Once = null;
            todo();
        }
        Vector3D at = __0.Position, step = at - _was;
        _was = at;
        if (step.LengthSquared() < Far * Far)
        {
            _step = step;
            return;
        }
        if (!__6 || _view == null)
            return; // a cut, which it deals with itself
        try
        {
            // As if it had come here the way it was going.
            object view = _view.GetValue(__instance)!;
            _last!.SetValue(view, at - _step);
            _lastWithCuts!.SetValue(view, at - _step);
            _view.SetValue(__instance, view);
        }
        catch (Exception)
        {
            _view = null; // the picture is then a little worse on that one frame, no more
        }
    }
}
