using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The setting for the Citizen tunnel at half the shading: left to the card as it comes, and never on by a slip of the pen.</summary>
public class TunnelShadingTests
{
    [Fact]
    public void It_comes_as_the_card_needs_it() => Assert.Equal(TunnelShading.Auto, new EffectSettings().TunnelShading);

    [Theory]
    [InlineData("Half", "Half")]
    [InlineData(" half ", "Half")]
    [InlineData("HALF", "Half")]
    [InlineData("full", "Full")]
    [InlineData("", "Auto")]
    [InlineData("nonsense", "Auto")]
    [InlineData(null, "Auto")]
    public void What_is_written_is_one_of_the_three(string? written, string meant) =>
        Assert.Equal(meant, new EffectSettings { TunnelShading = written! }.Sane().TunnelShading);

    [Theory]
    [InlineData("Auto", "Auto", false, false)]
    [InlineData("Auto", "Auto", true, true)]
    [InlineData("Auto", "High", true, false)]
    [InlineData("Auto", "Low", false, true)]
    [InlineData("Full", "Auto", true, false)]
    [InlineData("Full", "Low", true, false)]
    [InlineData("Half", "High", false, true)]
    public void It_goes_with_the_detail_unless_the_player_says(string shading, string detail, bool needed, bool half) =>
        Assert.Equal(half, TunnelShading.IsHalf(shading, detail, needed));

    /// <summary>A card on which the tunnel costs this much, half of it when halved; what the frame costs without it is 6 ms.</summary>
    private static TunnelDetail Flown(double tunnel, double seconds)
    {
        var detail = new TunnelDetail();
        for (double t = 0; t < seconds; t += 0.01)
            detail.Frame(t, t < 5 ? 6 : 6 + tunnel * (detail.Halved ? 0.54 : 1) * (1 - 0.16 * detail.LeftOut / TunnelDetail.Most), t >= 5);
        return detail;
    }

    [Fact]
    public void A_card_that_keeps_up_is_never_halved() => Assert.Equal((false, 0), (Flown(3, 60).Halved, Flown(3, 60).LeftOut));

    [Fact]
    public void One_that_does_not_is_halved_within_seconds_and_gets_its_detail_back()
    {
        Assert.True(Flown(8, 9).Halved);
        Assert.Equal((true, 0), (Flown(3.8, 60).Halved || Flown(4.6, 60).Halved, Flown(4.6, 60).LeftOut));
    }
}
