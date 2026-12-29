using System.Reflection;
using HarmonyLib;
using SE2Core;
using SharpGen.Runtime;
using Vortice.Direct3D12;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The Citizen tunnel's shader run once for every two pixels side by side (effects.json TunnelShading): the graphics card's variable rate
/// shading, set right before the renderer draws that tunnel and taken back right after (<see cref="TunnelDraw"/>), so nothing else is ever
/// drawn with it. The renderer is hooked only once a player asks for it or their card can't keep up, by its own thread and between two pictures; from then on until the
/// game is closed the hook stays and does nothing while it isn't wanted. Whatever goes wrong switches it off for good, with a line in the log.
/// </summary>
internal static class HalfShading
{
    private enum Stage { NotAsked, Asked, Ready, Refused }

    private static readonly ShadingRateCombiner[] AsSet = [ShadingRateCombiner.Passthrough, ShadingRateCombiner.Passthrough];

    private static volatile Stage _stage;
    private static bool _chosen, _drawnSo;
    // Of the renderer's thread alone: the list of commands that is at half the rate just now.
    private static ID3D12GraphicsCommandList5? _halved;

    /// <summary>Whether the tunnel is to be drawn so now. Read by the hook before each of the renderer's draws.</summary>
    public static volatile bool Wanted;

    /// <summary>Once a frame, by the game's own thread.</summary>
    /// <param name="shown">Whether this player is in a tunnel.</param>
    /// <param name="needed">Whether their graphics card can't keep up otherwise.</param>
    public static void Tick(EffectSettings settings, bool shown, bool needed)
    {
        bool chosen = TunnelShading.IsHalf(settings.TunnelShading, settings.TunnelDetail, needed) && FieldMaterial.CitizenNow(settings) && !FieldMaterial.Plain(settings);
        if (chosen && _stage == Stage.NotAsked)
            Ask();
        if (chosen != _chosen && _stage == Stage.Ready)
            Log.Write(chosen ? "Tunnel shading: half again." : "Tunnel shading: full again.");
        _chosen = chosen;
        Wanted = chosen && shown && _stage == Stage.Ready;
    }

    private static void Ask()
    {
        if (!Hooks.HalfShading.On || !Hooks.Seamless.On)
        {
            Refuse($"this version of the game draws in another way ({Hooks.HalfShading.OffReason ?? Hooks.Seamless.OffReason})");
            return;
        }
        _stage = Stage.Asked;
        RenderCarryOn.Once = Prepare;
    }

    /// <summary>By the renderer's thread, between two pictures: never while it might be in the very code that is hooked.</summary>
    private static void Prepare()
    {
        try
        {
            VariableShadingRateTier can = Offered();
            if (can == VariableShadingRateTier.NotSupported)
            {
                Refuse("the graphics card or its driver doesn't offer it (no variable rate shading)");
                return;
            }
            TunnelDraw.Hook(new Harmony(Hooks.HarmonyId));
            _stage = Stage.Ready;
            Log.Write($"Tunnel shading: half. The graphics card offers it (variable rate shading, {can}): the Citizen tunnel is drawn with one run of its shader for every two pixels.");
        }
        catch (Exception ex)
        {
            GiveUp(ex);
        }
    }

    /// <summary>What the graphics card says of it.</summary>
    private static VariableShadingRateTier Offered()
    {
        object wrap = AccessTools.Field(AccessTools.TypeByName("Keen.VRage.Render12.Core.CoreSystems"), "DeviceWrap").GetValue(null)!;
        var device = (ID3D12Device)AccessTools.Property(wrap.GetType(), "D3DDevice").GetValue(wrap)!;
        return Offered(device);
    }

    internal static VariableShadingRateTier Offered(ID3D12Device device) => device.CheckFeatureSupport<FeatureDataD3D12Options6>(Vortice.Direct3D12.Feature.Options6).VariableShadingRateTier;

    /// <summary>By the renderer's thread, right before one of the tunnel's draws.</summary>
    internal static void Begin(ID3D12GraphicsCommandList4 list)
    {
        End(); // (never two at a time)
        try
        {
            if (list.QueryInterfaceOrNull<ID3D12GraphicsCommandList5>() is not { } five)
            {
                Refuse("the renderer's commands don't take it (no ID3D12GraphicsCommandList5)");
                return;
            }
            _halved = five; // (known before it is set: whatever happens from here on, it is taken back)
            five.RSSetShadingRate(ShadingRate.Rate2x1, AsSet);
            if (!_drawnSo)
                Log.Write("Tunnel shading: the tunnel is being drawn at half the rate.");
            _drawnSo = true;
        }
        catch (Exception ex)
        {
            GiveUp(ex);
        }
    }

    /// <summary>Right after it, or when it was left by an exception: everything else is drawn as ever. Does nothing if there is nothing to take back.</summary>
    internal static void End()
    {
        if (_halved is not { } five)
            return;
        _halved = null;
        try
        {
            five.RSSetShadingRate(ShadingRate.Rate1x1, AsSet);
            five.Dispose(); // (only this reference to it)
        }
        catch (Exception ex)
        {
            GiveUp(ex);
        }
    }

    private static void GiveUp(Exception ex) => Refuse($"it failed and is switched off until the game is started again: {(ex as TargetInvocationException)?.InnerException ?? ex}");

    private static void Refuse(string why)
    {
        Wanted = false;
        _stage = Stage.Refused;
        Log.Write($"Tunnel shading: stays full, {why}.");
    }
}
