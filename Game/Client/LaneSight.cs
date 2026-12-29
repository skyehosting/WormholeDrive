using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Voxels.Components;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>
/// The lanes are hidden from everyone who isn't in them. Ships and people in a lane are left out of this player's picture, with
/// what burns on them, and their markers aren't drawn (<see cref="Markers.NotInLanes"/>), unless the player is in the same lane: so whoever
/// flies out there, or past, sees empty space and no signal going by. And for those in a lane, any rock that reaches into it is
/// left out of their picture, so that they pass through it unseen as the server lets them pass through it untouched.
/// </summary>
internal sealed class LaneSight(Session session, Unseen unseen, DrawnPlaces places)
{
    private const double LookEvery = 0.25;   // s between looks for what stands in the lanes
    private const double Settled = 0.5;      // s something has to stand in another lane than the view's before it goes: never for the frame the server moves a ship in or out
    private const double RockRoomFallback = 50_000; // m round a rock whose size the game doesn't say

    private List<Entity> _inLanes = [];
    private List<Entity> _rocks = [];
    private readonly Dictionary<Entity, (int Lane, int Mine, double Since)> _seen = new();
    private double _lookedAt = double.NegativeInfinity;
    private int _rocksFor = -1;
    private bool _spawnsPrevented;

    /// <summary>Whether rock reaches into the lane the view is in (as of the last look).</summary>
    public bool RockInLane => _rocks.Count > 0;

    /// <summary>Once a frame, before <see cref="Unseen.Settle"/>.</summary>
    public void Tick(Vector3D eye, double now)
    {
        if (!_spawnsPrevented)
        {
            _spawnsPrevented = true;
            try
            {
                LaneSpawns.Prevent(session, server: false);
            }
            catch (Exception)
            {
                // this game then spawns its own rocks out there too: those in a lane don't see them (below) and pass through them (OwnPassage)
            }
        }
        int mine = TransitLanes.LaneAt(eye);
        if (now - _lookedAt > LookEvery || mine != _rocksFor)
        {
            _lookedAt = now;
            _inLanes = session.GetEntitiesOfType<CubeGridComponent>().Concat(session.GetEntitiesOfType<CharacterComponent>())
                .Where(e => !e.Gone() && e.Data.TryGet<WorldTransform>(out WorldTransform at) && TransitLanes.LaneAt(at.Position) >= 0).ToList();
            _rocks = mine >= 0 ? RocksIn(mine) : [];
            _rocksFor = mine;
        }
        foreach (Entity e in _inLanes)
        {
            if (e.Gone() || !e.Data.TryGet<WorldTransform>(out WorldTransform at))
                continue;
            int lane = TransitLanes.LaneAt(at.Position);
            if (lane < 0 || lane == mine)
            {
                _seen.Remove(e);
                continue;
            }
            if (!_seen.TryGetValue(e, out var seen) || seen.Lane != lane || seen.Mine != mine)
                _seen[e] = seen = (lane, mine, now);
            if (now - seen.Since < Settled || places.Follows(e)) // (nor one that is drawn flying on, outside of its lane or in the player's, or will be in a moment: the renderer would have to begin with it anew)
                continue;
            unseen.Hide(e);
        }
        foreach (Entity gone in _seen.Keys.Where(e => e.Gone()).ToList())
            _seen.Remove(gone);
        foreach (Entity rock in _rocks)
            if (!rock.Gone())
                unseen.Hide(rock);
    }

    /// <summary>The rocks that may reach into a lane (by their size: more rather than fewer).</summary>
    private List<Entity> RocksIn(int lane)
    {
        Vector3D middle = TransitLanes.PositionOf(lane);
        double reach = TransitLanes.Spacing / 2 * Math.Sqrt(3);
        return session.GetEntitiesOfType<VoxelStorageComponentBase>().Where(rock => !rock.Gone() && rock.Data.TryGet<WorldTransform>(out WorldTransform at)
            && (at.Position - middle).Length() <= reach + (rock.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid ? (box.BoundingBox.Max - box.BoundingBox.Min).Length() : RockRoomFallback)).ToList();
    }
}
