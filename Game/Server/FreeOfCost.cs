using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Player;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using SE2Core;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Whose blocks use nothing up, as the game has it for its own batteries, tanks and reactors: those of players in creative, and of NPCs.
/// Asked each time, so a world that is switched to survival goes on by its rules from that moment.
/// </summary>
internal static class FreeOfCost
{
    private static bool _failed;

    public static bool For(Session session, Entity block)
    {
        try
        {
            if (session.Get<IGameMode>().IsCreative(block))
                return true;
            IdentityId owner = session.Get<OwnershipSessionComponent>().TryGetOwnerOf(block);
            return owner != default && session.Get<IdentitiesSessionComponent>().IsNPC(owner);
        }
        catch (Exception ex)
        {
            if (!_failed)
                Log.Write($"Whether a drive is in creative couldn't be told, so it pays: {ex.Message}");
            _failed = true;
            return false;
        }
    }
}
