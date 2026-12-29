using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The core of a drive that is switched off, and what is said of it.</summary>
public class RestTests
{
    private static readonly CoreHeat Core = new(new WormholeConfig().For(DriveSize.Industrial));
    private const double Dt = 1 / 60.0;

    /// <summary>The operator's wish: switching the drive off saves a core without coolant. It takes four times as long as coolant would.</summary>
    [Theory]
    [InlineData(224, 90), InlineData(466, 187), InlineData(710, 284), InlineData(1250, 500)]
    public void Switched_off_it_cools_by_itself(double degrees, double seconds)
    {
        var state = new HeatState(degrees);
        double t = 0;
        for (; state.Hot; t += Dt)
        {
            state = Core.Rest(state, Dt);
            Assert.False(state.Overloading);
            Assert.Null(Core.Left(state));
            Assert.False(Core.MustShut(state));
        }
        Assert.InRange(t, seconds - 1, seconds + 1);
        Assert.Equal(default, state);
    }

    /// <summary>Off with six seconds left and on again: it goes on at six seconds, not with a fresh minute.</summary>
    [Fact]
    public void Off_and_on_again_is_no_way_to_win_a_fresh_minute()
    {
        var state = new HeatState(1200);
        while (Core.Left(state) is null or > 6)
            state = Core.Step(state, 0, Dt, out _);
        double climb = state.Climb;
        state = Core.Rest(state, Dt);
        Assert.True(state.Resting && !state.Overloading);
        state = Core.Step(state with { Resting = false }, 0, Dt, out bool critical);
        Assert.False(critical);
        Assert.Equal(climb, state.Climb);
        Assert.InRange(Core.Left(state)!.Value, 5.9, 6.1);
        // With coolant it is cooled as ever.
        state = Core.Step(state, Core.Wanted(state, Dt), Dt, out _);
        Assert.False(state.Overloading);
    }

    [Fact]
    public void Its_last_second_is_soon_enough_and_a_core_that_has_shut_down_stays_shut_down()
    {
        HeatState last = Core.Rest(new HeatState(1999.9, 20), Dt);
        Assert.True(last is { Hot: true, Tripped: false } && last.Degrees < 1999.9);
        HeatState tripped = Core.Rest(new HeatState(900, 0, Tripped: true), 1);
        Assert.True(tripped.Tripped);
        Assert.Equal(900 - Core.RestsBy, tripped.Degrees, 6);
        Assert.Equal(12, Core.Rest(new HeatState(12), 0).Degrees);  // no time, no change
    }

    [Fact]
    public void The_panel_says_what_a_drive_that_is_off_is_doing()
    {
        HeatState hot = Core.Rest(new HeatState(812), 0);
        Assert.Equal("Switched off. The core rests: 812°, cold in about 5 min 25 s. No coolant is used.", OffLine.Of(hot, 0, Core.RestsBy));
        Assert.Contains("about 45 s.", OffLine.Of(hot with { Degrees = 112.5 }, 0, Core.RestsBy));
        Assert.Contains("about 2 min.", OffLine.Of(hot with { Degrees = 300 }, 0, Core.RestsBy));
        Assert.Equal("Switched off. Its wormhole still stands and heats the core: 812°, 3.4° more a second.", OffLine.Of(new HeatState(812), 3.42, Core.RestsBy));
        Assert.Equal("Switched off.", OffLine.Of(default, 0, Core.RestsBy));
    }

    /// <summary>"Open again to go anyway" is a yes to that jump, not to another.</summary>
    [Fact]
    public void A_second_press_counts_only_for_what_was_asked()
    {
        var asked = new AskTwice<string>(15);
        Assert.False(asked.Confirms("drive", "ahead 1000 km", 0));
        Assert.True(asked.Confirms("drive", "ahead 1000 km", 14));
        Assert.False(asked.Confirms("drive", "ahead 1000 km", 15));     // used up: the next one is asked again
        Assert.False(asked.Confirms("drive", "ahead 2000 km", 16));     // changed: asked anew
        Assert.True(asked.Confirms("drive", "ahead 2000 km", 17));
        Assert.False(asked.Confirms("drive", "ahead 2000 km", 18));
        Assert.False(asked.Confirms("drive", "ahead 2000 km", 40));     // too late
        Assert.False(asked.Confirms("another", "ahead 2000 km", 41));
    }
}
