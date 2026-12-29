using WormholeDrive.Rules;

namespace WormholeDrive.Game.Effects;

/// <summary>
/// Never shown: the game compiles a shader once something is made of its material, seen or not. One of each the tunnel may need, in
/// both styles, as the world loads: the style can be changed in the middle of a trip, and each part of one has a shader of its own.
/// Only Classic's while the other is held back (<see cref="TunnelRoute.CitizenReleased"/>).
/// </summary>
internal sealed class WarmTunnels : IDisposable
{
    private readonly List<(TunnelView View, FieldMaterial Material)> _all = new();

    public WarmTunnels(EffectSettings settings)
    {
        foreach (bool citizen in FieldMaterial.Plain(settings) || !TunnelRoute.CitizenReleased ? [false] : new[] { FieldMaterial.CitizenNow(settings), !FieldMaterial.CitizenNow(settings) }) // (theirs first)
        {
            foreach (TunnelPart part in citizen ? TunnelParts.Citizen : TunnelParts.Classic)
            {
                FieldMaterial material = FieldMaterial.Tunnel(settings, citizen: citizen);
                _all.Add((new TunnelView(material, part), material));
            }
        }
    }

    public void Dispose()
    {
        foreach ((TunnelView view, FieldMaterial material) in _all)
        {
            view.Dispose();
            material.Dispose();
        }
        _all.Clear();
    }
}
