using Keen.Game2.Simulation.GameSystems.Antennas;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Drive;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// Notices who comes by a station: everybody aboard a ship whose drive and antenna work, once it is near enough. Each drive is looked at
/// every five seconds, a few at a time, and what costs the least is asked first.
/// </summary>
internal sealed class Discoveries(PlaceBook book, Stations stations, WhoIsWhere people, Requests requests, Func<WormholeConfig> config)
{
    private readonly Turns<WormholeDriveComponent> _drives = new(5);
    private readonly Turns<WhoIsWhere.Player> _leaving = new(5);

    /// <summary>Somebody has found a station they never knew.</summary>
    public event Action<Asker, StationPlace>? Found;
    /// <summary>Somebody has found a gate of other people's.</summary>
    public event Action<Asker, string>? FoundGate;
    /// <summary>The gates on players' stations; null: none.</summary>
    public GateSights? Gates { get; set; }
    /// <summary>What a player's list holds has changed.</summary>
    public event Action<Asker>? Changed;

    public void Tick(double now, IReadOnlyCollection<WormholeDriveComponent> drives)
    {
        double near = config().DiscoverKm * 1000;
        foreach (WormholeDriveComponent drive in _drives.Now(now, () => drives))
            if (near > 0 && !drive.Entity.Gone() && drive.Working)
                Look(drive, near, now);
        foreach (WhoIsWhere.Player player in _leaving.Now(now, () => people.All(now)))
            Leaving(player, near);
    }

    private void Look(WormholeDriveComponent drive, double near, double now)
    {
        Vector3D at = drive.Entity.Data.GetWorldTransform().Position;
        if (TransitLanes.LaneAt(at) >= 0)
            return;
        List<StationPlace> beside = stations.All.Values.Where(s => (s.Middle - at).LengthSquared() <= near * near).ToList();
        List<string> gates = Gates?.Near(at, near).ToList() ?? [];
        if (beside.Count + gates.Count == 0)
            return;
        // (Every station is near its own gate, and most have nobody aboard.)
        List<WhoIsWhere.Player> aboard = people.Aboard(drive.Grid, now);
        if (aboard.Count == 0 || !HasAntenna(drive))
            return;
        foreach (WhoIsWhere.Player player in aboard)
            if (requests.WhoIs(player.Client) is { } who)
            {
                foreach (StationPlace station in beside)
                {
                    Discovery found = book.Discover(who.Key, station.Id);
                    if (found == Discovery.New)
                        Found?.Invoke(who, station);
                    if (found != Discovery.Known)
                        Changed?.Invoke(who);
                }
                foreach (string id in gates)
                {
                    Discovery found = Gates!.ComesBy(who.Key, id);
                    if (found == Discovery.New)
                        FoundGate?.Invoke(who, id);
                    if (found != Discovery.Known)
                        Changed?.Invoke(who);
                }
            }
    }

    /// <summary>What somebody forgot while they were beside it can be found again once they have left it.</summary>
    private void Leaving(WhoIsWhere.Player player, double near)
    {
        if (player.At is not { } at || requests.WhoIs(player.Client) is not { } who)
            return;
        foreach (string id in book.Near(who.Key).ToList())
            if ((stations.All.TryGetValue(id, out StationPlace? station) ? station.Middle : (Vector3D?)Gates?.Gates.Of(id)?.At) is not { } place || (place - at).Length() > 1.2 * near)
                book.Away(who.Key, id);
    }

    /// <summary>Whether an antenna works on a drive's ship or on what is docked to it.</summary>
    public static bool HasAntenna(WormholeDriveComponent drive) => WhoIsWhere.PartsOf(drive.Grid).Overlaps(WithAntenna(drive.World));

    /// <summary>All grids an antenna works on. From the antennas to their ships: a world has few of them, but a ship has thousands of blocks to look through.</summary>
    public static HashSet<Entity> WithAntenna(Session session)
    {
        var grids = new HashSet<Entity>();
        foreach (Entity antenna in session.GetEntitiesOfType<AntennaComponent>())
            if (!antenna.Gone() && !antenna.Data.Has<DisabledTag>() && antenna.TryGet<CubeBlockComponent>()?.Grid is { } grid) // (a person's suit has one too)
                grids.Add(grid.Entity);
        return grids;
    }
}
