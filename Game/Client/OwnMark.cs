using Keen.Game2.Client.GameSystems.GPS;
using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;

namespace WormholeDrive.Game.Client;

/// <summary>
/// A mark on this player's own screen, with a name and how far it is. It stands in the list the game keeps for blocks shown on the
/// HUD: never saved, on no map, and none of the player's GPS entries.
/// </summary>
internal sealed class OwnMark : IDisposable
{
    private readonly BlockMarkersClientSessionComponent _hud;
    private readonly GPSMarker _mark;

    public Vector3D At => _mark.Position;

    private OwnMark(BlockMarkersClientSessionComponent hud, string name, Vector3D at, ColorSRGB colour)
    {
        var look = Singleton<DefinitionManager>.Instance.GetConfiguration<GPSMarkersConfiguration>();
        _mark = new GPSMarker(look.PlayerMadeMarkerType, name, "", at, look.PlayerCreatedMarkerIcon, colour, alwaysShow: false, hidden: false, showOnMap: false);
        _hud = hud;
        _hud.Markers.Add(_mark);
    }

    /// <summary>Null: the game has no HUD to put it on yet.</summary>
    public static OwnMark? Put(Session session, string name, Vector3D at, ColorSRGB colour) =>
        session.TryGet<BlockMarkersClientSessionComponent>() is { } hud ? new OwnMark(hud, name, at, colour) : null;

    public void Dispose() => _hud.Markers.Remove(_mark);
}
