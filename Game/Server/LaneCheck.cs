using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using Keen.VRage.Voxels.Components;
using SE2Core;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Server;

/// <summary>
/// What stands in the lanes. A lane is taken only if no rock reaches into it and no ship or person stands in it that isn't
/// travelling; if none of the next ones is clear, those in it pass through whatever is there (<see cref="TransitLanes.PassageOf"/>). And what a game
/// saved before 0.8.18 left in the old lanes, 50 million km out, is brought to the same lane in the new block.
/// </summary>
internal sealed class LaneCheck(Session session, TeleportMarks marks)
{
    private const double RockRoomFallback = 50_000; // m round a rock whose size the game doesn't say

    /// <summary>Whether nothing stands in the lane but those on a trip (<paramref name="busy"/>).</summary>
    public bool Clear(int lane, ISet<Entity> busy)
    {
        Vector3D middle = TransitLanes.PositionOf(lane);
        double half = TransitLanes.Spacing / 2, reach = half * Math.Sqrt(3);
        foreach (Entity rock in session.GetEntitiesOfType<VoxelStorageComponentBase>().ToList())
        {
            if (rock.Gone() || !rock.Data.TryGet<WorldTransform>(out WorldTransform at))
                continue;
            double size = rock.Data.TryGet<BoundingBoxData>(out var box) && box.BoundingBox.IsValid ? (box.BoundingBox.Max - box.BoundingBox.Min).Length() : RockRoomFallback;
            if ((at.Position - middle).Length() > reach + size)
                continue;
            // Near enough to look closer: whether any of its rock is in the lane's own room.
            var room = BoundingBox.CreateFromHalfExtent(Vector3.Zero, new Vector3((float)half));
            try
            {
                if (rock.Get<VoxelStorageComponentBase>().Intersect(room, new WorldTransform(middle, Quaternion.Identity)) != ContainmentType.Disjoint)
                    return false;
            }
            catch (Exception)
            {
                return false; // a rock that can't be looked into (still loading): counted as in the way
            }
        }
        foreach (Entity e in session.GetEntitiesOfType<CubeGridComponent>().Concat(session.GetEntitiesOfType<CharacterComponent>()).ToList())
            if (!e.Gone() && !busy.Contains(e) && e.Data.TryGet<WorldTransform>(out WorldTransform where) && TransitLanes.LaneAt(where.Position) == lane)
                return false;
        return true;
    }

    /// <summary>Brings whatever stands in an old lane to the same place in the same lane of the new block. Says how many were moved.</summary>
    /// <param name="known">Whether the journal says where a lane comes out: what stands in any other is left where it is (the game spawned it there, round a ship that passed).</param>
    public int MoveFromOldLanes(Func<int, bool> known, double now)
    {
        int moved = 0;
        foreach (Entity e in session.GetEntitiesOfType<CubeGridComponent>().Concat(session.GetEntitiesOfType<CharacterComponent>()).ToList())
        {
            // (Who sits in a seat goes with the ship.)
            if (e.Gone() || e.Data.Has<EntityParentData>() || !e.Data.TryGet<WorldTransform>(out WorldTransform at))
                continue;
            int lane = TransitLanes.OldLaneAt(at.Position);
            if (lane < 0 || !known(lane))
                continue;
            bool moving = e.Data.TryGet(out RigidBodyData speed);
            e.Data.Teleport(new WorldTransform(TransitLanes.FromOldLane(at.Position, lane), at.Orientation));
            if (moving)
                e.Data.TryWrite(speed);
            if (e.TryGet<CubeGridComponent>() != null)
                marks.Keep([e], now);
            moved++;
        }
        if (moved > 0)
            Log.Write($"Brought {moved} ships and people from the old wormhole lanes (a game saved before 0.8.18) to the same lanes in the new place.");
        return moved;
    }
}
