using Keen.Game2.Simulation.GameSystems.GPS;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Player;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Definitions;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Reads a player's own GPS entries: those they made themselves and have switched on in the game's list. It only reads, and it is the
/// only thing in the plugin that may look there at all: tools/patchcheck goes through what is in here, instruction by instruction, and
/// fails if anything else names the game's GPS store, or if this makes any call that isn't on a short list of those that only read.
/// </summary>
internal sealed class OwnGps(Session session, Func<string, IdentityId?> player)
{
    private bool _failed;

    /// <param name="key">The player, by the id they are kept under. One the world doesn't know has none (the game would show somebody else's).</param>
    public IReadOnlyList<GpsEntry> Read(string key)
    {
        var entries = new List<GpsEntry>();
        try
        {
            if (player(key) is not { } known || !known.IsValid() || session.TryGet<InProcessPerPlayerDataSessionComponent>() is not { } kept
                || !kept.GetIdentityIds().Contains(known)) // (the game would put down an empty list for one it has nothing of. It has one of every player it knows, though: GPSSessionComponent asks for each one's as the world is loaded, and for whoever joins in the same moment as they become known)
                return entries;
            GPSMarkerTypeDefinition own = Singleton<DefinitionManager>.Instance.GetConfiguration<GPSMarkersConfiguration>().PlayerMadeMarkerType;
            foreach (GPSMarker entry in kept.GetPerPlayerData<GPSMarkersServerData>(known).GPSMarkers)
                // (What has an identifier was put there by the game or by another plugin: missions, contracts, where faction mates are at this moment.)
                if (entry is { Hidden: false, Identifier: null } && entry.GPSMarkerType == own)
                    entries.Add(new GpsEntry(entry.Name, entry.Position));
        }
        catch (Exception ex)
        {
            if (!_failed)
                Log.Write($"A player's own GPS entries can't be read, so none are offered as goals: {ex}");
            _failed = true;
            entries.Clear();
        }
        return entries;
    }
}
