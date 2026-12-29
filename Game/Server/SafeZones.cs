using Keen.Game2.Simulation.GameSystems.Player;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.SafeZones;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using SE2Core;

namespace WormholeDrive.Game.Server;

/// <summary>
/// What the game's safe zones protect. Whatever damages a block goes by the game's own rules, which ask this too; only what we take out of
/// a ship ourselves has to be asked for here. (The game's rules themselves would tell the players of each block refused.)
/// </summary>
internal sealed class SafeZones(Session session)
{
    /// <summary>The zones a ship or station is at least partly in; none while an admin has the server ignore them.</summary>
    public List<SafeZoneComponent> Over(CubeGridComponent grid) =>
        session.Get<GameModeSessionComponent>()?.IgnoreSafeZones == true ? []
            : session.GetEntitiesOfType<SafeZoneComponent>().Where(e => !e.Gone()).Select(e => e.Get<SafeZoneComponent>())
                .Where(z => z.IsInSafeZone(grid, SafeZoneComponent.ContainmentTest.IntersectsOrContains)).ToList();

    public static bool Protect(List<SafeZoneComponent> zones, CubeBlockComponent block) =>
        zones.Exists(z => z.IsInSafeZone(block, SafeZoneComponent.ContainmentTest.IntersectsOrContains));
}
