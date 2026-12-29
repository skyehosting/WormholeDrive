using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class TunnelRouteTests
{
    /// <summary>When, in seconds into a trip, the ship passes each landmark.</summary>
    private static IEnumerable<double> Moments(double seconds, int seed) =>
        Enumerable.Range(0, TunnelRoute.Stretches(seconds)).Where(i => TunnelRoute.WhatLies(i, seed) != Landmark.Nothing)
            .Select(i => (i + 0.5) * TunnelRoute.Stretch / TunnelRoute.Speed);

    [Fact]
    public void A_short_hop_holds_nothing_and_a_thousand_kilometres_one_bridge()
    {
        Assert.Empty(Moments(3, 5));
        Assert.Equal([7.5], Moments(10, 5));
        Assert.Equal([7.5, 12.5, 17.5], Moments(21, 5));
    }

    [Fact]
    public void Nothing_comes_up_just_before_the_end()
    {
        for (double seconds = 1; seconds < 200; seconds += 0.37)
            Assert.All(Moments(seconds, 3), m => Assert.True(m <= seconds - 1.99, $"{m} of {seconds}"));
    }

    [Fact]
    public void Only_one_fork_is_ever_in_sight()
    {
        // The shader looks only for the nearest fork, and sees 46 radii.
        for (int seed = 0; seed < 16; seed++)
        {
            int[] forks = Enumerable.Range(0, 63).Where(i => TunnelRoute.WhatLies(i, seed) == Landmark.Fork).ToArray();
            Assert.All(forks.Zip(forks.Skip(1)), p => Assert.True((p.Second - p.First) * TunnelRoute.Stretch > 2 * 46));
        }
    }

    [Fact]
    public void The_shader_reads_back_how_far_and_where_the_end_is()
    {
        uint state = TunnelRoute.Pack(12.345, -40, 3);
        Assert.Equal(12.345 * 6, (state & 0x3FFFF) / TunnelRoute.PathSteps, 1);
        Assert.Equal(40, (state >> 18) / 160.0, 2);
        Assert.Equal(0x3FFFFu, TunnelRoute.Pack(1e9, 1e9, 3) & 0x3FFFF);  // a very long trip stays in its bits
        Assert.Equal(0x3FFFu, TunnelRoute.Pack(0, 1e9, 3) >> 18);         // and an end beyond sight reads as none
        Assert.Equal(0u, TunnelRoute.Pack(5, 0, 0) & 0x3FFFF);            // nothing to pass: the field is a ripple's, and there is none
        Assert.Equal(2.5, (TunnelRoute.PackRipple(2.5) - 1) / 1024.0, 2);
        Assert.Equal(0u, TunnelRoute.PackRipple(Wake.Seconds + 1));
        Assert.True(TunnelRoute.PackRipple(Wake.Seconds - 0.001) < 1 << 18);
    }

    [Fact]
    public void On_the_way_out_the_shader_is_told_the_ripple_and_how_far_the_light_has_cleared()
    {
        uint state = TunnelRoute.PackOut(2.5, 0.4);
        Assert.Equal(TunnelRoute.PackRipple(2.5), state & 0x3FFFF);
        Assert.Equal(0.4, (state >> 18) / 127.0, 2);
        Assert.Equal((0u, 127u), (TunnelRoute.PackOut(null, -1) >> 18, TunnelRoute.PackOut(null, 9) >> 18));
        Assert.Equal((0, 0.5, 1), (TunnelRoute.Cleared(0, 0.9), TunnelRoute.Cleared(0.45, 0.9), TunnelRoute.Cleared(3, 0.9)));
        Assert.Equal(1, TunnelRoute.Cleared(0, 0)); // no fade at all
    }

    [Theory]
    [InlineData(30, 0), InlineData(30, -20), InlineData(30, 140), InlineData(30, 349), InlineData(30, 900), InlineData(120, 500)]
    public void And_that_the_sky_begins_behind_those_who_flew_out_ahead(double radius, double ahead)
    {
        uint state = TunnelRoute.PackOut(2.5, 0.4, TunnelRoute.Spares(ahead, radius));
        Assert.Equal((TunnelRoute.PackOut(2.5, 0.4) & 0x1FFFFFF), state & 0x1FFFFFF); // the ripple and the fade as ever
        double begins = (state >> 25) / 127.0 * Course.Mist(radius);
        if (ahead <= 0)
            Assert.Equal(0, begins); // at the opening's plane, as ever
        else
            Assert.InRange(begins, Math.Min(ahead, Course.Mist(radius)), Math.Min(Math.Sqrt(ahead * ahead + radius * radius) + Course.Mist(radius) / 127, Course.Mist(radius)));
    }

    [Theory]
    [InlineData(10), InlineData(62.3), InlineData(987)]
    public void The_size_carries_what_the_tunnel_stands_on(double radius)
    {
        float size = TunnelRoute.PackSize(radius, TunnelAnchor.Exit, 63, 13);
        uint bits = BitConverter.SingleToUInt32Bits(size);
        Assert.InRange(size / radius, 0.999, 1.001);
        Assert.Equal((2u, 63u, 13u), (bits & 3, (bits >> 2) & 63, (bits >> 8) & 15));
    }

    [Fact]
    public void Only_out_in_the_world_is_the_tunnel_masked()
    {
        // As WormholePixel.hlsl reads it.
        static bool Masked(float size) => (BitConverter.SingleToUInt32Bits(size) & 0x1FC) == 0x100;
        for (int route = 0; route < 16; route++)
        {
            Assert.True(Masked(TunnelRoute.PackSize(105, TunnelAnchor.Entrance, 0, route, true, true, masked: true)));
            Assert.False(Masked(TunnelRoute.PackSize(105, TunnelAnchor.Exit, 0, route, true, true)));
            for (int stretches = 1; stretches <= 63; stretches++)
                Assert.False(Masked(TunnelRoute.PackSize(105, TunnelAnchor.ShipExitAhead, stretches, route, masked: true)));
        }
    }

    [Fact]
    public void It_begins_in_the_colours_of_an_opening_that_still_tears()
    {
        // As WormholePixel.hlsl reads it.
        Assert.Equal(0x200u, BitConverter.SingleToUInt32Bits(TunnelRoute.PackSize(105, TunnelAnchor.Entrance, 0, 13, true, masked: true, tinted: true)) & 0x22FC);
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(TunnelRoute.PackSize(105, TunnelAnchor.Entrance, 0, 13, true, masked: true)) & 0x22FC);
        uint told = TunnelRoute.PackRipple(1.5) | TunnelRoute.PackStage(0.6, 61);
        Assert.Equal(0.6, (told >> 18 & 255) / 255.0 * 2, 2);
        Assert.Equal(61u, told >> 26);
        Assert.Equal(TunnelRoute.PackRipple(1.5), told & 0x3FFFF);
    }

    [Theory]
    [InlineData(0, 1), InlineData(0.5, 1), InlineData(1, 0), InlineData(1.05, 0), InlineData(1.9, 1), InlineData(2.1, 0)]
    public void It_is_orange_while_unsteady_and_blue_when_it_stands_open(double stage, double unsteady) =>
        Assert.Equal(unsteady, MouthCycle.Unsteady(stage), 6);

    [Theory]
    [InlineData(0, 1), InlineData(0.38, 1), InlineData(0.75, 0), InlineData(1, 0), InlineData(1.9, 0), InlineData(2.2, 0)]
    public void It_begins_dark_and_only_begins_so(double stage, double dark) =>
        Assert.Equal(dark, MouthCycle.Dark(stage), 6);

    /// <summary>
    /// With the web on, forks well before the end are hard turns; every one of them has straightened out again long before the exit can be seen,
    /// on a trip of any length: then the view looks straight down the tunnel at the exit, and the sky drawn in it lines up (Rules/FarSky.cs).
    /// </summary>
    [Fact]
    public void Every_hard_turn_is_over_long_before_the_exit_shows()
    {
        int turns = 0;
        for (double seconds = 1; seconds <= TunnelRoute.LongestPath / TunnelRoute.Speed; seconds += 0.25)
        {
            int stretches = TunnelRoute.Stretches(seconds);
            for (int stretch = 0; stretch < stretches; stretch++)
            {
                if (!TunnelRoute.HardTurn(stretch, stretches))
                    continue;
                turns++;
                double straight = (stretch + 0.5) * TunnelRoute.Stretch + TunnelRoute.TurnSettled, exitShows = seconds * TunnelRoute.Speed - TunnelRoute.Reach;
                Assert.True(exitShows - straight >= 4 * TunnelRoute.Speed, $"{seconds} s: the turn in stretch {stretch} straightens out {exitShows - straight:0.0} radii before the exit shows");
            }
        }
        Assert.True(turns > 0);
        // Only forks turn, and the first trips long enough for one have it in the first fork (stretch 2), the twelve-second mark.
        Assert.False(TunnelRoute.HardTurn(1, 63));
        Assert.False(TunnelRoute.HardTurn(3, 63));
        Assert.True(TunnelRoute.HardTurn(2, 6));
        Assert.False(TunnelRoute.HardTurn(2, 5));
        Assert.True(TunnelRoute.HardTurn(8, 12));
        Assert.False(TunnelRoute.HardTurn(8, 11));
    }

    [Theory]
    [InlineData(true, 1f, 1f), InlineData(true, 0f, 0f), InlineData(true, 2f, 2f), InlineData(true, 3.5f, 3.5f), InlineData(true, 7f, 5f), InlineData(true, -1f, 0f),
     InlineData(true, float.NaN, 0f), InlineData(false, 1f, 0f), InlineData(false, 2f, 0f)]
    public void The_tunnel_is_told_how_much_of_the_web_to_draw(bool branches, float strength, float told) =>
        Assert.Equal(told, TunnelRoute.Web(branches, strength));

    [Fact]
    public void The_shader_is_told_the_style_with_the_web()
    {
        Assert.Equal(2f, TunnelRoute.Told(2f, false));
        Assert.Equal(19f, TunnelRoute.Told(3f, true));
        Assert.Equal(21f, TunnelRoute.Told(9f, true));   // (the web held at 5, so the style never runs into it)
        // Round a ship that sways of itself the Citizen tunnel is told so; Classic is steered the same either way.
        Assert.Equal(27f, TunnelRoute.Told(3f, true, sways: true));
        Assert.Equal(2f, TunnelRoute.Told(2f, false, sways: true));
        Assert.Equal((TunnelRoute.Citizen, TunnelRoute.Citizen, TunnelRoute.Classic, TunnelRoute.Classic, TunnelRoute.Classic),
            (TunnelRoute.Style("citizen"), TunnelRoute.Style(" Citizen "), TunnelRoute.Style("classic"), TunnelRoute.Style("Abyss"), TunnelRoute.Style(null)));
    }
}
