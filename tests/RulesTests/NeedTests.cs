using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class NeedTests
{
    private static readonly CoolantPlan IceFirst = new(CoolantKind.Ice, CoolantKind.Hydrogen), IceOnly = new(CoolantKind.Ice, null);

    [Fact]
    public void Enough_is_plain_barely_enough_is_orange_and_too_little_is_red()
    {
        Assert.Equal([NeedLevel.Fine, NeedLevel.Tight, NeedLevel.Short, NeedLevel.Fine], new[] { Need.Of(200, 100), Need.Of(105, 100), Need.Of(99, 100), Need.Of(0, 0) });
        Need power = Need.Power(1670, 900, 200);
        Assert.Equal(NeedLevel.Short, power.Level);
        Assert.Contains("570 kWh MISSING", power.Text);
        Assert.DoesNotContain("MISSING", Need.Power(1670, 900, 4000).Text);
        WormholeConfig industrial = new WormholeConfig().For(DriveSize.Industrial);
        Assert.Null(Need.Fit(40, 100, industrial));
        Assert.Null(Need.Fit(3, 20, industrial));
        Assert.Equal((NeedLevel.Tight, "Ship: 150 m wide, a tight fit for this generator: keep to the middle"), (Need.Fit(150, 250, industrial)!.Value.Level, Need.Fit(150, 250, industrial)!.Value.Text));
        Assert.Equal((NeedLevel.Short, "Ship: 180 m wide, TOO WIDE: this generator takes ships up to 166 m"), (Need.Fit(180, 250, industrial)!.Value.Level, Need.Fit(180, 250, industrial)!.Value.Text));
        // More than a full drive has: charging doesn't help there, unless the batteries make it up.
        Need much = Need.Power(8000, 900, 200, 5400);
        Assert.Contains("TOO MUCH for this generator, it stores 5.40 MWh: jump less far, or open it less wide or less long", much.Text);
        Assert.Equal(power.Level, much.Level);
        Assert.Contains("MISSING", Need.Power(8000, 900, 3000, 5400).Text);
        Assert.DoesNotContain("TOO MUCH", Need.Power(5000, 5400, 0, 5400).Text);
    }

    /// <summary>In creative, and for an NPC's drive, what there is has no end: nothing is missing, and no line says so.</summary>
    [Fact]
    public void Where_nothing_is_used_up_nothing_is_missing()
    {
        const double Free = double.PositiveInfinity;
        List<Need> all = [Need.Power(1670, Free, 0), Need.PowerOfBoth(900, 0, Free), Need.Lasting(IceFirst, (100, 350), (Free, Free)), Need.LastingTogether(Free), .. Need.Coolant(IceFirst, (5000, 17_500), (Free, Free), "to cool it")];
        Assert.Equal(5, all.Count);
        Assert.All(all, need => Assert.Equal(NeedLevel.Fine, need.Level));
        Assert.All(all, need => Assert.DoesNotContain("MISSING", need.Text));
        Assert.All(all, need => Assert.DoesNotContain(double.PositiveInfinity.ToString(), need.Text));
        Assert.Equal((450.0, 450.0, 0.0), SharedLoad.Draw(900, Free, 500)); // (the other station pays its half as ever)
        Assert.Equal((800.0, 100.0, 0.0), SharedLoad.Draw(900, Free, 100));
    }

    /// <summary>A generator has eaten the ice since: the line goes from plain to orange (the backup steps in), and to red once that isn't enough either.</summary>
    [Fact]
    public void Coolant_that_goes_missing_is_seen()
    {
        (double, double) wanted = (5000, 17_500);
        List<Need> full = Need.Coolant(IceFirst, wanted, (9000, 0), "").ToList(), half = Need.Coolant(IceFirst, wanted, (2500, 20_000), "").ToList(), gone = Need.Coolant(IceFirst, wanted, (2500, 5000), "").ToList();
        Assert.Equal((NeedLevel.Fine, NeedLevel.Fine), (full[0].Level, full[1].Level));   // (an empty backup is no trouble while there is ice)
        Assert.Equal((NeedLevel.Tight, NeedLevel.Fine), (half[0].Level, half[1].Level));
        Assert.Equal((NeedLevel.Short, NeedLevel.Short), (gone[0].Level, gone[1].Level));
        Assert.Contains($"{2500:N0} kg MISSING", gone[0].Text);
        Assert.Contains($"{3750:N0} L MISSING", gone[1].Text);                             // half of it is left for the hydrogen: 8,750 of 17,500 L
        Need alone = Assert.Single(Need.Coolant(IceOnly, wanted, (2500, 99_999), ""));
        Assert.Equal(NeedLevel.Short, alone.Level);                                       // no backup: the hydrogen aboard doesn't count
    }

    [Fact]
    public void A_gate_says_how_long_its_coolant_lasts()
    {
        Assert.Contains($"{5:F1} hours", Need.Lasting(IceOnly, (100, 350), (500, 0)).Text);
        Assert.Contains($"{10:F1} hours", Need.Lasting(IceFirst, (100, 350), (500, 1750)).Text);
        Assert.Contains("21 days", Need.Lasting(IceOnly, (100, 350), (50_000, 0)).Text);
        Assert.Equal((NeedLevel.Short, NeedLevel.Tight), (Need.Lasting(IceOnly, (100, 350), (5, 0)).Level, Need.Lasting(IceOnly, (100, 350), (50, 0)).Level));
    }
}
