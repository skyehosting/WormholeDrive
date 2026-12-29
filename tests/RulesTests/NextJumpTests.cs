using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class NextJumpTests
{
    private static readonly WormholeConfig Large = new WormholeConfig().For(DriveSize.Large), Small = new WormholeConfig().For(DriveSize.Small);

    [Theory]
    [InlineData(500f, 500)]
    [InlineData(3f, 10)]
    [InlineData(9999f, 2000)]
    [InlineData(float.NaN, 10)]
    [InlineData(123.456f, 123.45600128173828)]   // the slider as it is, not rounded
    public void With_no_place_it_is_the_slider_as_today(float slider, double km) => Assert.Equal(new NextJump(JumpAim.Ahead, km) { Whole = km, Along = km }, NextJump.Ahead(slider, Large));

    [Theory]
    [InlineData(86.2, 86, 87)]
    [InlineData(999.4, 999, 1000)]
    [InlineData(1204, 1200, 1210)]
    [InlineData(14_578, 14_600, 14_600)]
    [InlineData(0.4, 0, 1)]
    [InlineData(2000, 2000, 2000)]
    public void Distances_are_told_roughly(double km, double told, double paid) => Assert.Equal((told, paid), (RoughKm.Of(km), RoughKm.Up(km)));

    /// <summary>What is paid says no more about where the place is than the row does.</summary>
    [Fact]
    public void The_price_tells_nothing_finer()
    {
        for (double km = 11; km < 2000; km += 0.37)
        {
            NextJump next = NextJump.To(km, Large, towards: false);
            Assert.Equal(next.Kilometres, RoughKm.Of(next.Kilometres));
            Assert.InRange(next.Kilometres, km - 1e-9, Math.Max(km + 1, 1.01 * km));
            Assert.InRange(next.Kilometres, Large.ShipMinKm, Large.Drive.MaxKm);
        }
    }

    [Theory]
    [InlineData(6, InReach.TooNear)]
    [InlineData(10, InReach.Yes)]
    [InlineData(2000, InReach.Yes)]
    [InlineData(2000.01, InReach.TooFar)]
    public void Reach_goes_by_the_true_distance(double km, InReach reach) => Assert.Equal(reach, NextJump.To(km, Large, false).Reach);

    [Fact]
    public void A_leg_reaches_and_leaves_enough_for_the_last_jump()
    {
        foreach (WormholeConfig rules in new[] { Large, Small, Large with { Drive = Large.Drive with { MaxKm = 40 } }, Large with { Drive = Large.Drive with { MaxKm = 100_000 } } })
            for (double km = rules.Drive.MaxKm * 1.0001; km < 9 * rules.Drive.MaxKm; km *= 1.003)
            {
                double left = km;
                int jumps = 0;
                while (NextJump.To(left, rules, towards: true) is { Aim: JumpAim.Towards } leg)
                {
                    Assert.True(leg.Along + NextJump.Slack(rules) <= leg.Kilometres + 1e-9);         // paid for all it may turn out to be
                    Assert.InRange(leg.Kilometres, rules.ShipMinKm, rules.Drive.MaxKm);
                    left -= leg.Along - NextJump.Slack(rules);
                    Assert.True(left - 2 * NextJump.Slack(rules) >= rules.ShipMinKm);  // (wherever within its five kilometres it came out)
                    jumps++;
                }
                Assert.Equal(InReach.Yes, NextJump.Judge(left, rules));
                Assert.InRange(jumps + 1, NextJump.Jumps(km, rules), NextJump.Jumps(km, rules) + 1);
            }
    }

    [Fact]
    public void A_place_just_out_of_reach_takes_a_leg_a_little_shorter() // case 131
    {
        NextJump leg = NextJump.To(2004, Large, towards: true);
        Assert.Equal(JumpAim.Towards, leg.Aim);
        Assert.InRange(leg.Along, 1900, 1994);
        Assert.Equal(2, NextJump.Jumps(2004, Large));
    }

    /// <summary>With a goal, a leg and the slider: quote, stored price and what the drive fills up to are of the same distance, and a full drive can pay.</summary>
    [Fact]
    public void One_distance_for_price_charging_and_coolant()
    {
        foreach (NextJump next in new[] { NextJump.Ahead(100, Large), NextJump.To(1512.3, Large, false), NextJump.To(3380, Large, true), NextJump.To(3380, Large, false) })
        {
            JumpQuote quote = JumpQuote.For(Large, next.Kilometres, 125, 20);
            Assert.Equal(next.Kilometres, quote.Kilometres);
            Assert.True(new PowerPrice(Large).Store() >= quote.TotalKwh);
            Assert.Equal(new CoreHeat(Large).ToOpen(next.Kilometres) + new CoreHeat(Large).Holding(next.Kilometres) * 20, quote.Heat.Degrees, 9);
        }
    }
}
