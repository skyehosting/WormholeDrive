using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class DockingTests
{
    [Fact]
    public void Refresh_only_a_stale_passage_filter_after_clearance()
    {
        Assert.True(Docking.RefreshLayer(true, 16, "WormholePassage1", "HeavyGrids"));
        Assert.True(Docking.RefreshLayer(true, 31, "WormholePassage8", "Characters"));
        Assert.False(Docking.RefreshLayer(false, 16, "WormholePassage1", "HeavyGrids"));
        Assert.False(Docking.RefreshLayer(true, 151, "WormholePassage1", "HeavyGrids"));
        Assert.False(Docking.RefreshLayer(true, 16, "WormholePassage1", "WormholePassage1"));
        Assert.False(Docking.RefreshLayer(true, 16, "Grids", "HeavyGrids"));
        Assert.False(Docking.RefreshLayer(true, 16, "unknown", "HeavyGrids"));
    }

    [Fact]
    public void Havok_writes_are_after_shared_and_driven_inputs_and_before_step()
    {
        Assert.Equal(407, Docking.HavokSlot(893, 403, 404, 405, 408));
        Assert.Equal(56, Docking.HavokSlot(87, 52, 53, 54, 57));
        Assert.Equal(-1, Docking.HavokSlot(87, -1, 53, 54, 57));
        Assert.Equal(-1, Docking.HavokSlot(87, 52, -1, 54, 57));
        Assert.Equal(-1, Docking.HavokSlot(87, 52, 53, -1, 57));
        Assert.Equal(-1, Docking.HavokSlot(87, 52, 53, 54, -1));
        Assert.Equal(-1, Docking.HavokSlot(87, 52, 53, 54, 55));
        Assert.Equal(-1, Docking.HavokSlot(87, 52, 55, 54, 57));
        Assert.Equal(-1, Docking.HavokSlot(87, 52, 53, 54, 87));
    }

    [Fact]
    public void Client_runs_strictly_between_physics_output_and_render()
    {
        Assert.Equal(76, Docking.ClientSlot(87, 57, 67, 69, 77));
        Assert.Equal(70, Docking.ClientSlot(87, 57, 69, 69, 71));
        Assert.Equal(-1, Docking.ClientSlot(87, 57, 67, 69, 70));
        Assert.Equal(-1, Docking.ClientSlot(87, 57, 67, 69, 69));
        Assert.Equal(-1, Docking.ClientSlot(87, -1, 67, 69, 77));
        Assert.Equal(-1, Docking.ClientSlot(87, 57, -1, 69, 77));
        Assert.Equal(-1, Docking.ClientSlot(87, 57, 67, -1, 77));
        Assert.Equal(-1, Docking.ClientSlot(87, 57, 67, 69, -1));
        Assert.Equal(-1, Docking.ClientSlot(87, 57, 67, 69, 87));
        Assert.Equal(-1, Docking.ClientSlot(87, 57, 56, 69, 77));
        Assert.Equal(-1, Docking.ClientSlot(87, 57, 71, 69, 77));
    }

    [Theory]
    [InlineData(3.536, 5.352)]
    [InlineData(2.988, 5.100)]
    [InlineData(18.3, 4.0)]
    public void Restore_only_after_the_stern_collision_and_view_are_clear(double solid, double view)
    {
        var exit = new DockExit();
        double last = Math.Max(solid, view);
        for (int i = 0; i / 100.0 < last; ++i)
            Assert.False(exit.Ready(i / 100.0, i / 100.0 >= view, i / 100.0 >= solid));
        Assert.False(exit.Ready(last, true, true));
        Assert.False(exit.Ready(last + .49, true, true));
        Assert.True(exit.Ready(last + .51, true, true));
    }

    [Fact]
    public void A_second_passage_resets_the_clear_interval()
    {
        var exit = new DockExit();
        Assert.False(exit.Ready(0, true, true));
        Assert.False(exit.Ready(1.99, true, true));
        Assert.False(exit.Ready(2, false, true));
        Assert.False(exit.Ready(3, true, true));
        Assert.False(exit.Ready(3.4, true, false));
        Assert.False(exit.Ready(4, true, true));
        Assert.True(exit.Ready(4.5, true, true));
    }

    [Fact]
    public void Remote_clients_can_finish_and_lost_events_cannot_leave_physics_overridden()
    {
        var remote = new DockExit();
        Assert.False(remote.Ready(4, null, null));
        Assert.False(remote.Ready(5, true, null));
        Assert.True(remote.Ready(5.5, true, null));
        var lost = new DockExit();
        Assert.False(lost.Ready(60, null, false));
        Assert.True(lost.Ready(65, null, false));
    }

    [Fact]
    public void Movement_is_after_shared_motion_but_before_collection()
    {
        Assert.Equal(439, Docking.Slot(438, 600, [411, 438], [439, 450, 470]));
        Assert.Equal(90, Docking.Slot(89, 130, [80, 85], [91, 92]));
        Assert.Equal(-1, Docking.Slot(89, 130, [90], [91]));
        Assert.Equal(-1, Docking.Slot(89, 130, [88], [89]));
    }

    [Fact]
    public void Missing_groups_are_not_a_safe_fallback()
    {
        Assert.Equal(-1, Docking.Slot(-1, 130, [0], [1]));
        Assert.Equal(-1, Docking.Slot(89, 90, [88], [90]));
        Assert.Equal(-1, Docking.Slot(89, 130, [-1], [91]));
        Assert.Equal(-1, Docking.Slot(89, 130, [88], [-1]));
        Assert.Equal(-1, Docking.Slot(89, 130, [88], []));
    }

    [Fact]
    public void Never_write_from_a_flush_or_a_stale_world()
    {
        Assert.True(Docking.CanWrite(true, false, true, 439, 439));
        Assert.False(Docking.CanWrite(false, false, true, 439, 439));
        Assert.False(Docking.CanWrite(true, true, true, 439, 439));
        Assert.False(Docking.CanWrite(true, false, false, 439, 439));
        Assert.False(Docking.CanWrite(true, false, true, 439, 438));
        Assert.False(Docking.CanWrite(true, false, true, -1, -1));
    }

    [Fact]
    public void Ordinary_jitter_and_quaternion_sign_are_not_separation()
    {
        var q = Quaternion.Identity;
        Assert.True(Docking.Aligned(.033, q, new Quaternion(0, 0, 0, -1)));
        Assert.True(Docking.Aligned(.1, q, q));
        Assert.False(Docking.Aligned(.101, q, q));
        Assert.False(Docking.Aligned(0, q, new Quaternion(0, 0, 1, 0)));
        Assert.False(Docking.Aligned(double.NaN, q, q));
        Assert.False(Docking.Aligned(0, q, default));
    }

    [Fact]
    public void Recheck_through_the_late_encounter_without_per_frame_polling()
    {
        Assert.Equal(0, Docking.Samples[0]);
        Assert.True(Docking.Samples[^1] > 71);
        Assert.True(Docking.Samples.Length <= 12);
        Assert.True(Docking.Samples.Zip(Docking.Samples.Skip(1)).All(s => s.First < s.Second));
    }
}
