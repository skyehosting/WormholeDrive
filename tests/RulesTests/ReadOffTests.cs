using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What a player's game reads off the others' flight, for nobody tells it: their courses, the tunnel's speed, whose turn it is.</summary>
public class ReadOffTests
{
    [Theory]
    [InlineData(380, 20, 1.0), InlineData(380, 20, 4.0), InlineData(550, 40, 6.5), InlineData(800, 6, 0.6), InlineData(357, 9, 3.0)]
    public void From_the_speed_of_one_moment_it_is_known_how_far_a_ship_still_comes_up(double behind, double seconds, double age)
    {
        const double cruise = 100, speedIn = 60;
        var course = new Course(-70, behind, seconds, 30, 8, 5) { SpeedIn = speedIn - cruise };
        double Against(double t) => (course.Along(t + 1e-3, false) - course.Along(t - 1e-3, false)) / 2e-3;
        CatchUp still = CatchUp.Read(Against(age), age, seconds, speedIn - cruise);
        Assert.InRange(still.Left(0) - (course.Home - course.Along(age, false)), -1.5, 1.5);
        foreach (double later in new[] { 0.5, 1.5, 3 })
            Assert.InRange(still.Left(later) - (course.Home - course.Along(age + later, false)), -1.5, 1.5);
        Assert.InRange(still.Settled, 0, Math.Max(0, course.Gliding - age));
    }

    [Fact]
    public void The_tunnels_own_speed_is_read_off_a_ship_with_nobody_ahead_and_what_the_server_tells_comes_first()
    {
        foreach (double tunnel in new[] { 60.0, 100, 180 })
        {
            var course = new Course(0, 0, 20, 30, 8, 1) { SpeedIn = 50 - tunnel };
            var cruise = new Cruise();
            Assert.Equal(100, cruise.Speed);
            for (double t = 0; t < 3; t += 1 / 60.0)
                cruise.Read(tunnel + (course.Along(t + 1e-3, false) - course.Along(Math.Max(0, t - 1e-3), false)) / (t > 1e-3 ? 2e-3 : 1e-3 + t), t, 20, 50);
            Assert.InRange(cruise.Speed, tunnel - 0.5, tunnel + 0.5);
            cruise.Told(77);
            cruise.Read(500, 1, 20, 50);
            Assert.Equal(77, cruise.Speed);
        }
    }

    [Fact]
    public void They_are_let_out_one_at_a_time_and_the_next_when_the_one_before_is_clear()
    {
        const double deep = 120;
        // (90 m long at 50 m/s: its stern is out after 210 / 50 seconds, and one more.)
        double[] turns = LetOut.Turns(10, deep, [], [new(12, 45, 50), new(13, 8, 50), new(30, 8, 100)]);
        Assert.Equal([12, 12 + (90 + deep) / 50 + 1, 30], turns);
        Assert.Equal([15.0], LetOut.Turns(10, deep, [new(10, 40, 50)], [new(12, 45, 50)])); // (the exit is still in use)
        Assert.Equal([10.0], LetOut.Turns(10, deep, [new(-2, 40, 50)], [new(4, 45, 50)])); // (long due: at any moment)
        Assert.Equal(15, LetOut.Clears(1000, deep, 50));                   // (the server never waits longer)
        Assert.Equal(1, LetOut.Clears(45, null, 50));                      // (put out before the exit: one second)
    }

    [Fact]
    public void Everybody_comes_out_as_fast_as_they_went_in_unless_this_server_has_it_otherwise()
    {
        Assert.Equal((80, 50), (LetOut.Speed(80, 60, 60), LetOut.Speed(20, 60, 60)));
        Assert.Equal(100, LetOut.Speed(20, 60, 100));
    }
}
