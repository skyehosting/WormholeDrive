using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class TrailTests
{
    private static readonly Way Entrance = new(new Vector3D(1e6, 0, 0), Vector3D.UnitX), Exit = new(new Vector3D(-3e6, 2e6, 0), Vector3D.UnitY);

    private static Sighted At(Vector3D at, Vector3D speed, double time) => new(at, speed, time, 8, 6);

    [Fact]
    public void It_is_told_by_its_places_alone_that_a_ship_is_taken_in_and_let_out()
    {
        var trail = new Trail(Leg.Before);
        trail.See(1.00, At(Entrance.Place(119, default), 80 * Entrance.Axis, 1.00), Entrance, 30, null);
        Assert.Equal((Leg.Before, false), (trail.Leg, trail.Moved));
        trail.See(1.02, At(TransitLanes.PositionOf(21), 80 * Entrance.Axis, 1.02), Entrance, 30, null);
        Assert.Equal((Leg.Lane, 21, true, 80.0, 1.02), (trail.Leg, trail.Lane, trail.Moved, trail.SpeedIn, trail.TakenAt));
        // Where it would be had it not been moved: there are those of its parts that this game hasn't heard of yet.
        Assert.InRange((trail.Before(1.02)!.Value.At - Entrance.Place(119 + 80 * 0.02, default)).Length(), 0, 0.01);
        trail.See(1.04, At(TransitLanes.PositionOf(21) + 2 * Entrance.Axis, 100 * Entrance.Axis, 1.04), Entrance, 30, null);
        Assert.False(trail.Moved);
        Assert.NotNull(trail.Before(1.04));
        Assert.Null(trail.Before(1.6));
        trail.See(21, At(Exit.Place(-127, default), 80 * Exit.Axis, 21), Entrance, 30, Exit);
        Assert.Equal((Leg.After, -1, true, 21.0), (trail.Leg, trail.Lane, trail.Moved, trail.OutAt));
        Assert.Equal(80, trail.SpeedOut, 3);
    }

    [Fact]
    public void Let_out_far_from_the_exit_or_moved_out_in_the_world_and_it_is_not_on_this_way_any_more()
    {
        foreach (Vector3D there in new[] { Exit.Place(20_000, default), Entrance.Place(0, default) })
        {
            var trail = new Trail(Leg.Before);
            trail.See(0, At(TransitLanes.PositionOf(3), default, 0), Entrance, 30, Exit);
            trail.See(0.02, At(there, default, 0.02), Entrance, 30, Exit);
            Assert.Equal(Leg.Elsewhere, trail.Leg);
        }
    }

    [Fact]
    public void One_let_out_before_the_player_is_told_of_the_exit_is_behind_it_as_soon_as_they_are()
    {
        var trail = new Trail(Leg.Before);
        trail.See(1, At(Entrance.Place(119, default), 80 * Entrance.Axis, 1), Entrance, 30, null);
        trail.See(2, At(TransitLanes.PositionOf(3), 100 * Entrance.Axis, 2), Entrance, 30, null);
        trail.See(8, At(Exit.Place(-127, default), 80 * Exit.Axis, 8), Entrance, 30, null);
        Assert.Equal(Leg.Elsewhere, trail.Leg);
        trail.See(8.5, At(Exit.Place(-87, default), 80 * Exit.Axis, 8.5), Entrance, 30, Exit);
        Assert.Equal((Leg.After, false, 8.0), (trail.Leg, trail.Moved, trail.OutAt));
        Assert.Equal(80, trail.SpeedOut, 3);
    }

    [Theory]
    [InlineData(127, 0, 0, false)]     // through the middle
    [InlineData(127, 40, 25, false)]   // slanted: it was 6 m from the middle as it came through
    [InlineData(127, 92, 0, true)]     // through an opening beside this one
    [InlineData(-127, 0, 0, true)]     // from the other side
    [InlineData(480, 0, 0, true)]      // into another one, far behind this
    public void Who_goes_into_another_opening_or_through_this_one_from_its_other_side_is_not_on_this_way(double along, double aside, double across, bool lost)
    {
        var trail = new Trail(Leg.Before);
        trail.See(1, At(Entrance.Place(along, new Vector3D(aside, 0, 0)), Entrance.Place(Math.Sign(along) * 80, new Vector3D(across, 0, 0)) - Entrance.Middle, 1), Entrance, 30, null);
        trail.See(1.02, At(TransitLanes.PositionOf(3), 100 * Entrance.Axis, 1.02), Entrance, 30, null);
        Assert.Equal((Leg.Lane, true, lost, lost), (trail.Leg, trail.Moved, trail.Lost, double.IsNaN(trail.TakenAt)));
    }

    [Fact]
    public void One_that_came_out_of_this_very_opening_may_go_in_again()
    {
        var trail = new Trail(Leg.Before);
        trail.See(1, At(TransitLanes.PositionOf(3), -100 * Entrance.Axis, 1), Entrance, 30, null);
        trail.See(2, At(Entrance.Place(127, default), -80 * Entrance.Axis, 2), Entrance, 30, null);
        Assert.Equal(Leg.Elsewhere, trail.Leg);
        trail.See(4, At(Entrance.Place(-33, default), -80 * Entrance.Axis, 4), Entrance, 30, null);
        Assert.Equal(Leg.Before, trail.Leg);
        trail.See(9, At(Entrance.Place(127, default), 80 * Entrance.Axis, 9), Entrance, 30, null);
        trail.See(9.1, At(TransitLanes.PositionOf(4), 100 * Entrance.Axis, 9.1), Entrance, 30, null);
        Assert.Equal((Leg.Lane, false, 9.1), (trail.Leg, trail.Lost, trail.TakenAt));
    }

    [Fact]
    public void Somebody_already_in_a_lane_was_taken_in_nobody_knows_when()
    {
        var trail = new Trail(Leg.Before);
        trail.See(5, At(TransitLanes.PositionOf(3), default, 5), Entrance, 30, null);
        Assert.Equal((Leg.Lane, false), (trail.Leg, trail.Moved));
        Assert.True(double.IsNaN(trail.TakenAt) && trail.Age(5) > 100);
    }

    [Fact]
    public void A_line_of_flight_is_the_same_line_beyond_an_exit_that_faces_another_way()
    {
        var aside = new Vector3D(4, -7, 0);
        Assert.InRange((Exit.Aside(Exit.Place(33, aside)) - aside).Length(), 0, 1e-4);
        Assert.Equal(33, Exit.Along(Exit.Place(33, aside)), 4);
        Quaternion turn = Exit.TurnFrom(Entrance);
        Assert.InRange((Vector3D.Transform(Entrance.Place(5, aside) - Entrance.Middle, turn) - (Exit.Place(5, aside) - Exit.Middle)).Length(), 0, 1e-4);
        Assert.Equal(Quaternion.Identity, Entrance.TurnFrom(Entrance));
    }
}
