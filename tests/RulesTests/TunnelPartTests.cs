using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Which of the tunnel's shaders is on: each leaves out what can't be seen where it is used, so using one too long would show.</summary>
public class TunnelPartTests
{
    private static TunnelPart Part(double held, int stretches = 9, bool citizen = true) =>
        TunnelParts.For(citizen, TunnelRoute.PackSize(60, TunnelAnchor.Exit, stretches, 5, flies: true), TunnelRoute.Pack(20, held, stretches));

    [Fact]
    public void Citizen_has_one_for_the_ends_one_for_ends_in_sight_and_one_for_the_long_way_between()
    {
        Assert.Equal([TunnelPart.CitizenEnd, TunnelPart.CitizenEnd, TunnelPart.CitizenDeep, TunnelPart.CitizenDeep, TunnelPart.CitizenFar, TunnelPart.CitizenFar],
            new[] { 0, 27.9, 28.1, 102.3, 102.4, 5000 }.Select(held => Part(held)));
        Assert.Equal(TunnelPart.CitizenFar, Part(-300)); // (behind, as well as ahead)
    }

    /// <summary>The shader mixes Classic's clouds in from 26 radii off an end on, and is told of an end only within 102.4.</summary>
    [Fact]
    public void None_is_used_where_what_it_leaves_out_would_show()
    {
        for (double held = 0; held < 130; held += 0.01)
        {
            TunnelPart part = Part(held);
            Assert.True(held > 26 || part == TunnelPart.CitizenEnd, $"{part} at {held}");
            Assert.True(TunnelRoute.Pack(20, held, 9) >> 18 == 16383 || part != TunnelPart.CitizenFar, $"{part} at {held}");
        }
    }

    [Fact]
    public void Out_in_the_world_an_end_is_right_there_whatever_the_numbers_say() =>
        Assert.Equal(TunnelPart.CitizenEnd, TunnelParts.For(true, TunnelRoute.PackSize(60, TunnelAnchor.Exit, 0, 5, flies: true, masked: true, outsideOnly: true), TunnelRoute.PackOut(null, 1)));

    [Fact]
    public void Classic_has_one_for_all() => Assert.All(new double[] { 0, 50, 5000 }, held => Assert.Equal(TunnelPart.Classic, Part(held, citizen: false)));
}
