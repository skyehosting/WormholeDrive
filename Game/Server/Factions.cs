using Keen.Game2.Simulation.GameSystems.Factions;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using SE2Core;

namespace WormholeDrive.Game.Server;

/// <summary>Who is with whom, asked of the game each time: whoever leaves a faction is a stranger from that moment. Also for players who are away.</summary>
/// <param name="player">The game's own number of a player, by the key they are kept under.</param>
internal sealed class Factions(Session session, Func<string, IdentityId?> player)
{
    private readonly Dictionary<string, IdentityId> _players = new();
    private bool _failed;

    /// <summary>Whether two players are one and the same, or in one faction.</summary>
    public bool Together(string a, string b)
    {
        if (a == b)
            return true;
        try
        {
            return Of(a) is { } one && Of(b) is { } other && session.Get<IFactions>().InSameFaction(one, other);
        }
        catch (Exception ex)
        {
            if (!_failed)
                Log.Write($"The game's factions can't be asked, so everybody counts as a stranger: {ex}");
            _failed = true;
            return false;
        }
    }

    private IdentityId? Of(string key)
    {
        if (key.Length == 0)
            return null;
        if (!_players.TryGetValue(key, out IdentityId known) && player(key) is { } found)
            _players[key] = known = found;
        return known == default ? null : known;
    }
}
