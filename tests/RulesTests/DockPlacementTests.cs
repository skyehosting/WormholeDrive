using Keen.VRage.Core;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class DockPlacementTests
{
    [Fact]
    public void Existing_and_new_sections_follow_the_same_rotated_grid_after_exit()
    {
        var motion = new WorldTransform(new Vector3D(1490050, -2148, -3837902), new Quaternion(.5f, -.5f, .5f, .5f));
        var grid = new RelativeTransform(new Vector3(-6, 2, 7), new Quaternion(0, .70710677f, 0, .70710677f));
        var section = new RelativeTransform(new Vector3(8, -4, 24), Quaternion.Identity);
        var old = new RelativeTransform(grid.Position + new Vector3(10, 0, -5), grid.Orientation);
        var stale = old * section;
        var target = DockPlacement.SectionOffset(section, grid, stale);
        var expected = section * (grid * motion);
        Assert.True(Vector3D.Distance((target * motion).Position, expected.Position) < .001);
        Assert.True(Docking.Aligned(0, (target * motion).Orientation, expected.Orientation));
        Assert.Equal(target, DockPlacement.SectionOffset(section, grid, target));
        var close = new RelativeTransform(target.Position + new Vector3(.001f, 0, 0), target.Orientation);
        Assert.Equal(close, DockPlacement.SectionOffset(section, grid, close));
    }

    [Fact]
    public void A_bad_or_unrelated_section_aborts_before_writing()
    {
        var id = RelativeTransform.Identity;
        Assert.Throws<InvalidOperationException>(() => DockPlacement.SectionOffset(default, id, id));
        Assert.Throws<InvalidOperationException>(() => DockPlacement.SectionOffset(id, default, id));
        Assert.Throws<InvalidOperationException>(() => DockPlacement.SectionOffset(id, id, default));
        var tooFar = new RelativeTransform(new Vector3(26, 0, 0), Quaternion.Identity);
        Assert.Throws<InvalidOperationException>(() => DockPlacement.SectionOffset(id, id, tooFar));
    }

    [Fact]
    public void Move_only_the_carrier_in_the_rotated_motion_frame_of_trip_11244()
    {
        // Frame +16.23s. Positions measured in game, rotations varied for the test.
        var motion = new WorldTransform(new Vector3D(1490050, -2148, -3837902), new Quaternion(.5f, -.5f, .5f, .5f));
        var carrier = At(1490056.7461, -2147.4504, -3837909.6306);
        var miner = new WorldTransform(new Vector3D(1490052.1577, -2148.2297, -3837889.8108),
            new Quaternion(0f, .70710677f, 0f, .70710677f));
        var target = At(1490046.2883, -2146.2452, -3837904.7104);
        WorldTransform[] before = [carrier, miner];
        var local = before.Select(body => (RelativeTransform)WorldTransform.GetRelativeTransform(body, motion)).ToArray();
        var original = local.ToArray();
        Assert.True(DockPlacement.Solve([Pair(carrier, target, 32.86f), Pair(miner, miner, 32.86f)], out var goals));
        var desired = DockPlacement.MotionOffsets(before, goals, local);
        int writes = 0;
        DockPlacement.Commit(before, goals, i => local[i] * motion, (i, _) =>
        {
            Assert.Equal(0, i);
            local[i] = desired[i];
            ++writes;
        });
        Assert.Equal(1, writes);
        Assert.Equal(original[1], local[1]);
        Assert.InRange((local[0].Position - original[0].Position).Length(), 11.619f, 11.621f);
        Assert.True(Vector3D.Distance((local[0] * motion).Position, target.Position) < .001);
        Assert.True(Vector3D.Distance((local[1] * motion).Position, miner.Position) < .001);
    }

    [Fact]
    public void Local_repair_rejects_inconsistent_frames_and_missing_reference()
    {
        WorldTransform[] before = [At(8, 0, 0), At(0, 16, 0)];
        RelativeTransform[] local = [new(new Vector3(8, 0, 0), Quaternion.Identity),
            new(new Vector3(0, 16, 0), Quaternion.Identity)];
        Assert.Throws<InvalidOperationException>(() =>
            DockPlacement.MotionOffsets(before, [At(0, 0, 0), At(0, 15, 0)], local));
        Assert.Throws<InvalidOperationException>(() =>
            DockPlacement.MotionOffsets(before, [At(0, 0, 0), before[1]], [local[0], RelativeTransform.Identity]));
        Assert.Throws<InvalidOperationException>(() =>
            DockPlacement.MotionOffsets(before, [At(0, 0, 0), before[1]], [default, local[1]]));
    }

    [Fact]
    public void Recompute_only_the_miner_offset_without_changing_rotated_carrier()
    {
        var carrier = new WorldTransform(new Vector3D(12345, -345678, 9999979), new Quaternion(.5f, .5f, -.5f, .5f));
        RelativeTransform[] local = [new(new Vector3(1, 3, 2), Quaternion.Identity),
            new(new Vector3(-5, 0, 16), new Quaternion(.5f, -.5f, .5f, .5f))];
        var before = local.Select(body => body * carrier).ToArray();
        var expected = new RelativeTransform(new Vector3(-2, 1, 16), local[1].Orientation);
        var result = DockPlacement.MotionOffsets(before, [before[0], expected * carrier], local);
        Assert.Equal(local[0], result[0]);
        Assert.True((result[1].Position - expected.Position).Length() < .001f);
        Assert.True(Docking.Aligned(0, result[1].Orientation, expected.Orientation));
    }

    [Fact]
    public void Repair_the_physical_carrier_with_a_correct_miner_at_fifty_metres_per_second()
    {
        // 15276 / 19:47:03.308. Use the measured Havok positions, even when
        // the render component has already been corrected for one frame.
        var carrier = At(1490312.5083, -2193.2829, -3837457.1318);
        var miner = At(1490319.3199, -2196.4565, -3837442.8521);
        WorldTransform[] before = [At(1490319.3765, -2197.0276, -3837458.8542),
            At(1490319.3198, -2196.4565, -3837442.8523)];
        var physical = before.ToArray();
        var frame = new[] { Pair(before[0], carrier, 50), Pair(before[1], miner, 50) };
        Assert.True(DockPlacement.Solve(frame, out var goals));
        Assert.InRange(Vector3D.Distance(before[0].Position, goals[0].Position), 8.009, 8.011);
        var writes = new List<int>();
        DockPlacement.Commit(before, goals, i => physical[i], (i, target) =>
        {
            writes.Add(i);
            physical[i] = target;
        });
        Assert.Equal(new[] { 0 }, writes);
        Assert.Equal(before[1], physical[1]);
        Assert.True(Vector3D.Distance(carrier.Position, physical[0].Position) < .001);
        Assert.True(DockPlacement.Solve([Pair(physical[0], carrier, 50), Pair(physical[1], miner, 50)], out var next));
        Assert.Equal(physical, next);
    }

    [Fact]
    public void Whole_group_translation_instead_of_relative_repair_is_detected_and_reversed()
    {
        WorldTransform[] before = [At(8, 0, 0), At(0, 16, 0)];
        var physical = before.ToArray();
        Assert.Throws<AggregateException>(() => DockPlacement.Commit(before, [At(0, 0, 0), before[1]],
            i => physical[i], (i, target) =>
            {
                var dx = target.Position.X - physical[i].Position.X;
                for (int j = 0; j < physical.Length; ++j)
                    physical[j] = At(physical[j].Position.X + dx, physical[j].Position.Y, 0);
            }));
        Assert.Equal(before, physical);
    }

    [Fact]
    public void Roll_back_even_when_a_second_write_throws_after_changing_the_body()
    {
        WorldTransform[] before = [At(8, 0, 0), At(0, 16, 0), At(1, 20, 0)];
        var physical = before.ToArray();
        Assert.Throws<AggregateException>(() => DockPlacement.Commit(before, [At(0, 0, 0), before[1], At(0, 20, 0)],
            i => physical[i], (i, target) =>
            {
                physical[i] = target;
                if (i == 2 && target.Position.X == 0) throw new InvalidOperationException("test");
            }));
        Assert.Equal(before, physical);
    }

    [Fact]
    public void All_members_must_pass_preflight_before_any_write()
    {
        WorldTransform[] before = [At(8, 0, 0), At(0, 16, 0)];
        int writes = 0;
        foreach (var invalid in new[] { At(0, 42, 0), At(double.NaN, 0, 0), default(WorldTransform) })
            Assert.Throws<InvalidOperationException>(() => DockPlacement.Commit(before, [At(0, 0, 0), invalid],
                i => before[i], (_, _) => writes++));
        Assert.Throws<InvalidOperationException>(() => DockPlacement.Commit(before, [At(0, 0, 0), before[1]],
            i => i == 1 ? At(1, 16, 0) : before[i], (_, _) => writes++));
        Assert.Equal(0, writes);
    }

    [Fact]
    public void At_rest_only_the_displaced_carrier_is_corrected()
    {
        var client = At(1489954.9178, -2116.6429, -3838140.0283);
        var server = At(1489953.5594, -2116.6038, -3838138.6690);
        var miner = At(1489957.7339, -2118.9067, -3838123.2515);
        Assert.InRange(Vector3D.Distance(client.Position, server.Position), 1.921, 1.923);
        Assert.True(DockPlacement.Solve([Pair(client, server), Pair(miner, miner)], out var goals, out var reason));
        Assert.Empty(reason);
        Assert.Equal(server, goals[0]);
        Assert.Equal(miner, goals[1]);
    }

    [Fact]
    public void Distinguish_unsafe_correction_from_missing_motion_reference()
    {
        var a = At(0, 0, 0);
        var b = At(0, 40, 0);
        Assert.False(DockPlacement.Solve([Pair(a, b), Pair(b, b)], out _, out var limit));
        Assert.Contains("out of bounds", limit);
        Assert.False(DockPlacement.Solve([Pair(a, b, 10), Pair(b, a, 10)], out _, out var reference));
        Assert.Contains("moving reference", reference);
    }

    [Fact]
    public void Large_lateral_error_at_five_metres_per_second_is_repaired()
    {
        var carrier = At(1489887.3535, -2094.2115, -3838114.5603);
        var miner = At(1489894.3181, -2097.1493, -3838100.3032);
        var replica = At(1489880.8536, -2097.5776, -3838084.5592);
        Assert.InRange(Vector3D.Distance(miner.Position, replica.Position), 20.720, 20.722);
        Assert.True(DockPlacement.Solve([Pair(carrier, carrier, 5.24f), Pair(replica, miner, 5.24f)], out var result));
        Assert.Equal(carrier, result[0]);
        Assert.True(Vector3D.Distance(miner.Position, result[1].Position) < .001);
    }

    private static WorldTransform At(double x, double y, double z) => new(new Vector3D(x, y, z), Quaternion.Identity);
    private static DockPlacement.Grid Pair(WorldTransform local, WorldTransform server, float speed = 0) =>
        new(local, server, server, new Vector3(speed, 0, 0));

    [Fact]
    public void Correct_the_docked_ship_at_rest_without_moving_the_carrier()
    {
        var carrier = At(1489911.4417, -2061.0112, -3838128.0237);
        var miner = At(1489917.5725, -2064.7954, -3838113.5868);
        var replica = At(1489912.9204, -2068.0965, -3838115.1328);
        Assert.InRange(Vector3D.Distance(miner.Position, replica.Position), 5.91, 5.911);
        Assert.True(DockPlacement.Solve([Pair(carrier, carrier), Pair(replica, miner)], out var corrected));
        Assert.Equal(carrier, corrected[0]);
        Assert.Equal(miner, corrected[1]);
    }

    [Fact]
    public void The_smaller_ship_can_be_the_correct_one()
    {
        var carrier = At(6424.1588, -44998.0904, -314557.4568);
        var miner = At(6438.0903, -44996.0933, -314565.3613);
        var replica = At(6425.5475, -44996.8383, -314557.0586);
        Assert.InRange(Vector3D.Distance(carrier.Position, replica.Position), 1.911, 1.913);
        Assert.True(DockPlacement.Solve([Pair(replica, carrier, 50), Pair(miner, miner, 50)], out var corrected));
        Assert.True(Vector3D.Distance(carrier.Position, corrected[0].Position) < .001);
        Assert.Equal(miner, corrected[1]);
    }

    [Fact]
    public void One_tick_of_motion_is_not_a_displacement()
    {
        var a = Pair(At(1, 0, 0), At(0, 0, 0), 60);
        var b = Pair(At(1, 16, 0), At(0, 16, 0), 60);
        Assert.True(DockPlacement.Solve([a, b], out var same));
        Assert.Equal(a.Client, same[0]);
        Assert.Equal(b.Client, same[1]);
        Assert.True(DockPlacement.Solve([a, b with { Client = At(1, 11, 2) }], out var corrected));
        Assert.Equal(b.Client, corrected[1]);
    }

    [Fact]
    public void No_partial_fix_without_a_safe_complete_group()
    {
        var a = Pair(At(0, 3, 0), At(0, 0, 0), 50);
        var b = Pair(At(0, 8, 0), At(0, 16, 0), 50);
        Assert.False(DockPlacement.Solve([a, b], out _));
        Assert.False(DockPlacement.Solve([a], out _));
        Assert.False(DockPlacement.Solve([a with { Client = a.Server }, b with { Target = At(1, 17, 0) }], out _));
        Assert.False(DockPlacement.Solve([a with { Client = a.Server }, b with { Client = At(0, 500, 0) }], out _));
        Assert.False(DockPlacement.Solve([a with { Client = a.Server }, b with { Client = At(0, double.NaN, 0) }], out _));
    }

    [Fact]
    public void Require_current_clear_same_frame_and_matching_membership()
    {
        Assert.True(Docking.Fresh(1100, 1000, 1000, true, 2, 2));
        Assert.False(Docking.Fresh(1151, 1000, 1000, true, 2, 2));
        Assert.False(Docking.Fresh(1100, 1000, 1016, true, 2, 2));
        Assert.False(Docking.Fresh(1100, 1000, 1000, false, 2, 2));
        Assert.False(Docking.Fresh(1100, 1000, 1000, true, 2, 3));
        Assert.False(Docking.Fresh(1100, 1000, 1000, true, 0, 0));
    }
}
