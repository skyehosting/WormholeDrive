using SE2Core;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// How much detail this player's Citizen tunnel is drawn with (effects.json TunnelDetail): all of it, the least, or by how long their
/// graphics card takes (<see cref="TunnelDetail"/>), which is listened to only while that is what decides.
/// </summary>
internal sealed class DetailChoice : IDisposable
{
    private readonly TunnelDetail _auto = new();
    private RenderTimes? _times;

    /// <summary>Whether the card can't keep up with less detail alone.</summary>
    public bool Halved => _auto.Halved;

    /// <summary>Once a frame, before the tunnel is placed: how many steps of detail to leave out.</summary>
    /// <param name="shown">Whether the tunnel was in the picture.</param>
    /// <param name="measuring">The benchmark is on and leaves it out every other second: those times say nothing.</param>
    public int LeftOut(double now, EffectSettings settings, bool shown, bool measuring)
    {
        if (settings.TunnelDetail != TunnelDetail.Auto || !FieldMaterial.CitizenNow(settings) || FieldMaterial.Plain(settings))
        {
            Dispose();
            return settings.TunnelDetail == TunnelDetail.Low ? TunnelDetail.Most : 0;
        }
        _times ??= new RenderTimes("Tunnel detail");
        int before = _auto.LeftOut;
        bool halved = _auto.Halved;
        while (_times.TryTake(out var frame))
            if (!measuring)
                _auto.Frame(now, frame.Cost.Gpu, shown);
        if (before != _auto.LeftOut && (before == 0 || _auto.LeftOut is 0 or TunnelDetail.Most))
            Log.Write($"Tunnel detail (Auto): {_auto.LeftOut} of {TunnelDetail.Most} steps left out now.");
        if (_auto.Halved && !halved)
            Log.Write("Tunnel detail (Auto): the graphics card can't keep up with less detail alone.");
        return _auto.LeftOut;
    }

    public void Dispose()
    {
        _times?.Dispose();
        _times = null;
    }
}
