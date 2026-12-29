using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.GameSystems.ManagedWorldAreas;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// The game's managed areas: places of the world with their wrecks and ships, put away while nobody is near. A ship is let go of its area
/// as somebody takes its controls (ManagedWorldAreaPilotableComponent) or as it leaves the area's box (ManagedWorldArea). Neither happens
/// in time for what goes into a wormhole without a pilot of its own: a wreck docked to a ship, a part on a hinge, a loose piece.
/// </summary>
internal sealed class WorldAreas(Session session)
{
    /// <summary>
    /// Just before they are moved: those who travel are let go of their areas, the way the game does it itself. They keep their owner,
    /// their name and all that is in them; the area no longer puts them away or sets them back, and the game's clean-up of too many grids
    /// may take them like any other ship. They stay so should the move fail.
    /// </summary>
    /// <returns>How many were let go.</returns>
    public int LetGo(Travellers group)
    {
        try
        {
            if (session.TryGet<ManagedWorldAreaSessionComponent>() is not { } areas)
                return 0;
            (int free, int held) = AreaRelease.LetGo(group.Members, one => !one.Gone() && one.Data.Has<ManagedByWorldAreaTag>(), areas.TryUnmanage,
                ex => Log.Write($"Something that goes into a wormhole couldn't be let go of its place in the world: {ex.Message}"));
            if (free > 0)
                Log.Write($"{free} of those going into a wormhole belonged to a place in the world (a wreck, an outpost), and are let go of it, as if they had been flown out.");
            if (held > 0)
                Log.Write($"{held} of those going into a wormhole still belong to a place in the world: the game may put them away with it.");
            return free;
        }
        catch (Exception ex)
        {
            Log.Write($"The world's places couldn't be asked who belongs to them, the trip goes on: {ex.Message}");
            return 0;
        }
    }
}
