using Keen.Game2.Client.GameSystems.CameraSystems;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.EngineComponents;
using WormholeDrive.Game.Effects;

namespace WormholeDrive.Game.Client;

/// <summary>What happens to the player's view: a breath of blue light and a kick wider as it passes a mouth, and a shake when one tears open nearby.</summary>
internal sealed class ScreenEffects : IDisposable
{
    // (Without throwing: a game patch that renamed it only loses the view's widening, not the whole effect.)
    private static readonly HarmonyLib.AccessTools.FieldRef<CameraComponent, float?>? CustomFovField = FindFov();

    private static HarmonyLib.AccessTools.FieldRef<CameraComponent, float?>? FindFov()
    {
        try
        {
            return HarmonyLib.AccessTools.FieldRefAccess<CameraComponent, float?>("_customFov");
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>The field of view something has set, ours or another's; and, if this game hides it, one that looks set by another, so ours is never used.</summary>
    private static float? CustomFov(CameraComponent camera) => CustomFovField != null ? CustomFovField(camera) : float.NaN;
    private CameraComponent? _stretched;
    private const float Wide = 0.55f; // of the widest kick, all the way through the tunnel: speed is felt at the edges of the view
    private float _flash, _flashing, _stretch, _kick, _rush;
    private bool _cut;
    private float? _ourFov;
    private readonly Random _random = new();
    private double _bumpAt = double.NaN;

    /// <summary>The view has passed a mouth. Both sides of it look the same there, so there is little to hide; a cut is another matter.</summary>
    public void Cross(bool cut)
    {
        (_flash, _kick, _cut) = (1f, 1f, cut); // (they swell, they don't snap: Tick)
    }

    /// <summary>The ship drums as it races through the tunnel: never quite evenly, and never so much that it hurts to look at.</summary>
    /// <param name="rush">0 outside, 1 at full speed.</param>
    public void Rush(CameraComponent camera, double rush, double now, EffectSettings settings)
    {
        _rush = (float)rush;
        double swell = 0.65 + 0.35 * Math.Sin(now * 2.3) * Math.Sin(now * 3.7 + 1);
        float power = (float)(2.2 * rush * swell) * Math.Clamp(settings.Rumble, 0f, 3f);
        if (power > 0.05f)
            camera.Entity.TryGet<CameraShakeComponent>()?.Shake(new CameraShakeArgs { Power = power });
    }

    /// <summary>Now and then, never on a beat: a light bump, as if the ship rode over something in the tunnel. True when one came now.</summary>
    /// <param name="rush">0 outside, 1 at full speed.</param>
    public bool Bump(CameraComponent camera, double rush, double now, EffectSettings settings)
    {
        if (rush < 0.3 || settings.TunnelBumps <= 0)
        {
            _bumpAt = double.NaN;
            return false;
        }
        if (double.IsNaN(_bumpAt))
            _bumpAt = now + 1 + 3 * _random.NextDouble();
        if (now < _bumpAt)
            return false;
        _bumpAt = now + 1.5 + 4 * _random.NextDouble();
        float power = (float)((1.2 + 1.6 * _random.NextDouble()) * rush) * Math.Clamp(settings.TunnelBumps, 0f, 3f) * Math.Min(1f, settings.Rumble); // (Rumble 0 keeps the view still)
        if (power <= 0.05f)
            return false; // (no shake, nothing with it: Rumble 0 keeps the view still)
        camera.Entity.TryGet<CameraShakeComponent>()?.Shake(new CameraShakeArgs { Power = power });
        return true;
    }

    /// <summary>The wave of a collapsing wormhole has reached the view: a hard shake and the view kicks wide for a moment.</summary>
    /// <param name="strength">1 close to the ring, less further out (Rules/ShockWave.Hits).</param>
    public void Hit(CameraComponent camera, double strength, EffectSettings settings)
    {
        float power = (float)(9 * strength) * Math.Clamp(settings.ShockHit, 0f, 3f) * Math.Min(1f, settings.Rumble);
        if (power <= 0.05f)
            return;
        camera.Entity.TryGet<CameraShakeComponent>()?.Shake(new CameraShakeArgs { Power = power });
        _kick = Math.Max(_kick, (float)(0.7 * strength * Math.Min(1, settings.ShockHit) * Math.Min(1, settings.ViewStretch)));
    }

    /// <summary>The knock of going through a mouth.</summary>
    public void Jolt(CameraComponent camera, EffectSettings settings)
    {
        float power = 2f * Math.Clamp(settings.Rumble, 0f, 3f);
        if (power > 0.05f)
            camera.Entity.TryGet<CameraShakeComponent>()?.Shake(new CameraShakeArgs { Power = power });
    }

    /// <summary>Lightning has struck, or a blast gone off, beside the view or on the ship.</summary>
    public void Blast(CameraComponent camera, double distance, double force, EffectSettings settings)
    {
        float power = (float)((4 + 9 * force) * Math.Clamp(1 - distance / 220, 0.15, 1)) * Math.Clamp(settings.Rumble, 0f, 3f);
        if (power > 0.05f)
            camera.Entity.TryGet<CameraShakeComponent>()?.Shake(new CameraShakeArgs { Power = power });
    }

    /// <summary>A wormhole near the view tears open, stands open or falls shut.</summary>
    public void Shake(CameraComponent camera, Vector3D at, double radius, EffectSettings settings)
    {
        double distance = (camera.Entity.Data.GetWorldTransform().Position - at).Length();
        float power = (float)Math.Clamp(6 * (1 - distance / (radius * 12 + 300)), 0, 6) * Math.Clamp(settings.Rumble, 0f, 3f);
        if (power > 0.2f)
            camera.Entity.TryGet<CameraShakeComponent>()?.Shake(new CameraShakeArgs { Power = power });
    }

    public void Tick(CameraComponent camera, double seconds, EffectSettings settings)
    {
        _kick *= MathF.Exp(-(float)seconds / 0.9f);
        _stretch += (Math.Max(_kick, Wide * _rush) - _stretch) * (1f - MathF.Exp(-(float)seconds / 0.22f));
        float wider = _stretch * settings.ViewStretch;
        // Only while nothing else (the map, aiming down sights) has set its own field of view; and only ours is ever reset.
        float? current = CustomFov(camera);
        bool ours = current == null || current == _ourFov;
        if (wider > 0.004f && ours)
        {
            _ourFov = camera.FieldOfView * (1f + 0.16f * wider);
            camera.SetCustomFOV(_ourFov.Value);
            _stretched = camera;
        }
        else if (_stretched != null && (wider <= 0.004f || !ours))
        {
            if (CustomFov(_stretched) == _ourFov)
                _stretched.ResetCustomFOV();
            _stretched = null;
            _ourFov = null;
        }
        if (_flash <= 0.002f)
            return;
        _flashing += (_flash - _flashing) * (_cut ? 1f : 1f - MathF.Exp(-(float)seconds / 0.12f));
        // (Never above 1: the game asserts on a colour out of range, and Flash may be set as high as 2.)
        float alpha = Math.Clamp(_flashing * settings.Flash * (_cut ? 0.6f : 0.05f), 0f, 1f);
        _flash *= MathF.Exp(-(float)seconds / (_cut ? 0.35f : 0.5f));
        using ImmediateDrawBatch batch = RenderEngineComponent.Instance.RenderContracts.GetUISystem().CreateImmediateMainViewBatch(40, "WormholeFlash");
        Vector2I size = camera.Resolution;
        // One line as thick as the screen is high: a plain colour over all of it, with no picture needed.
        batch.DrawLine(new Vector2(0, size.Y / 2f), new Vector2(size.X, size.Y / 2f), new ColorSRGB(0.50f, 0.77f, 1f, alpha), size.Y, ignoreBounds: true);
    }

    public void Dispose()
    {
        if (_stretched != null && CustomFov(_stretched) == _ourFov)
            _stretched.ResetCustomFOV();
        _stretched = null;
    }
}
