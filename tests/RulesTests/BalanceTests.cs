using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class BalanceTests
{
    private static readonly WormholeConfig Defaults = new();
    private static readonly PowerPrice Price = new(Defaults);

    /// <summary>A gate pays for what a ship's wormhole doesn't have: it stands for good, both ways.</summary>
    [Theory]
    [InlineData(500, 25), InlineData(1000, 50), InlineData(2000, 100)]
    public void A_station_gate_takes_far_more_than_a_ships_wormhole_of_its_size(double km, double metres)
    {
        Assert.True(Price.ToOpenGate(km, metres) >= 2.9 * Price.ToOpen(km, metres));
        Assert.True(Price.ToHoldGate(km, metres) > 2.4 * Price.ToHold(km, metres), "both stations together");
    }

    [Fact]
    public void Holding_it_open_longer_costs_more_and_closing_early_gives_back_the_rest()
    {
        JumpQuote brief = JumpQuote.For(Defaults, 1000, 60, 20), lasting = JumpQuote.For(Defaults, 1000, 60, 120), usual = JumpQuote.For(Defaults, 1000, 60, 0);
        Assert.Equal(brief, usual);
        Assert.Equal(brief.OpenKwh, lasting.OpenKwh);
        Assert.Equal(6 * brief.HoldKwh, lasting.HoldKwh, 6);
        Assert.InRange(lasting.TotalKwh / brief.TotalKwh, 1.2, 2); // it is felt, and never more than the opening itself
        Assert.Equal(lasting.HoldKwh, lasting.Unused(-5));
        Assert.Equal(0.75 * lasting.HoldKwh, lasting.Unused(30), 6);
        Assert.Equal((0, 0), (lasting.Unused(120), lasting.Unused(500)));
        Assert.Equal((120, 5, 20), (Defaults.OpenFor(9999), Defaults.OpenFor(1), Defaults.OpenFor(double.NaN)));
        Assert.Equal(20, (Defaults with { MaxOpenSeconds = 0 }).OpenFor(90)); // a server that doesn't let pilots choose
        Assert.Equal(0, JumpQuote.For(Defaults with { PowerFactor = 0 }, 2000, 240, 120).TotalKwh);
    }

    /// <summary>What the defaults were set by: the game's own hydrogen tanks (8,000 and 32,000 L), and its smallest container for ice (16,800 kg).</summary>
    [Fact]
    public void The_coolant_of_a_jump_fits_the_games_own_tanks()
    {
        JumpQuote small = JumpQuote.For(Defaults.For(DriveSize.Small), 500, 25, 0), large = JumpQuote.For(Defaults, 2000, 60, 0);
        Assert.InRange(small.Hydrogen, 7000, 8000);
        Assert.InRange(large.Hydrogen, 28_000, 32_000);
        Assert.InRange(large.Ice, 7000, 16_800);
        Assert.True(JumpQuote.For(Defaults, 2000, 240, 0).Hydrogen > 1.9 * large.Hydrogen, "a wider wormhole takes more");
        Assert.True(large.Ice * 4 < large.Hydrogen * 1.5 && large.Ice * 4 > large.Hydrogen, "ice is worth a little less than the hydrogen made from it (4 L each): it needs no generator and no tank");
        JumpQuote off = JumpQuote.For(Defaults with { Cooling = "off" }, 2000, 60, 0);
        Assert.Equal((0, 0), (off.Hydrogen, off.Ice));
    }

    [Fact]
    public void Coolant_is_used_by_the_width_and_the_heat_goes_by_the_distance()
    {
        var core = new CoreHeat(Defaults);
        HeatState narrow = core.Opened(1000, 60), wide = core.Opened(1000, 240);
        Assert.Equal((narrow.Degrees, 1, 2), (wide.Degrees, narrow.Load, wide.Load));
        HeatState cooler = core.Step(wide, core.Wanted(wide, 1), 1, out _), hotter = core.Step(wide, 0, 1, out _);
        Assert.Equal((2, 2), (cooler.Load, hotter.Load)); // it stays what it was, cooled or not
    }

    /// <summary>Held open longer, or further, it takes more coolant, all of it used bit by bit as the heat comes: none of it before the wormhole is there.</summary>
    [Theory]
    [InlineData(1000, 20), InlineData(2000, 120), InlineData(500, 5)]
    public void Coolant_goes_as_the_heat_comes_and_comes_to_what_the_panel_said(double km, double open)
    {
        JumpQuote quote = JumpQuote.For(Defaults, km, 60, open);
        var core = new CoreHeat(Defaults);
        HeatState state = core.Opened(km, 60);
        double used = 0, hottest = 0, atFirst = 0;
        for (double t = 0; t < 600 && (state.Hot || t < 10 + open); t += 1 / 60.0)
        {
            double running = t is >= 10 && t < 10 + open ? core.Holding(km) : 0, taken = core.Wanted(state, 1 / 60.0, running);
            state = core.Step(state, taken, 1 / 60.0, out bool critical, running);
            Assert.False(critical);
            used += taken * state.Load * Defaults.HydrogenPerDegree;
            hottest = Math.Max(hottest, state.Degrees);
            if (t < 1)
                atFirst = used;
        }
        Assert.InRange(used, 0.97 * quote.Hydrogen, 1.03 * quote.Hydrogen);
        Assert.True(atFirst < 0.05 * quote.Hydrogen, "used up at once");
        Assert.True(hottest < Defaults.CriticalHeat);
        Assert.True(JumpQuote.For(Defaults, km, 60, open < 60 ? 2 * open + 5 : open / 2).Hydrogen > quote.Hydrogen == open < 60, "the longer open, the more");
    }

    /// <summary>A station gate where the server has station drives cooled: it goes on and on, and stays cold for as long as there is coolant; then it has its minute.</summary>
    [Fact]
    public void A_cooled_gate_runs_for_hours_and_overheats_only_without_coolant()
    {
        var core = new CoreHeat(Defaults.For(DriveSize.Station));
        double running = core.HoldingGate(4000), seconds = 0;
        HeatState state = default(HeatState) with { Load = 1 };
        for (int i = 0; i < 3600; i++)
            state = core.Step(state, core.Wanted(state, 1, running), 1, out _, running);
        Assert.Equal((0, 1), (state.Degrees, state.Load));
        bool critical = false;
        for (; !critical && seconds < 600; seconds++)
        {
            state = core.Step(state, 0, 1, out critical, running);
            Assert.True(state.Overloading || critical);
        }
        Assert.InRange(seconds, Defaults.OverloadSeconds, 2 * Defaults.OverloadSeconds + 1);
        Assert.True(core.HoldingGate(1e6) < Defaults.StationCoolingPerSecond && core.Holding(1e6) < Defaults.StationCoolingPerSecond, "more than any coolant could take away");
    }

    [Theory]
    [InlineData("either", CoolantKind.Ice, true, CoolantKind.Ice, CoolantKind.Hydrogen)]
    [InlineData("either", CoolantKind.Hydrogen, true, CoolantKind.Hydrogen, CoolantKind.Ice)]
    [InlineData("either", CoolantKind.Hydrogen, false, CoolantKind.Hydrogen, null)]
    [InlineData("either", null, false, CoolantKind.Ice, CoolantKind.Hydrogen)]
    [InlineData("ice", CoolantKind.Hydrogen, true, CoolantKind.Ice, null)]
    [InlineData("hydrogen", CoolantKind.Ice, true, CoolantKind.Hydrogen, null)]
    public void The_servers_rule_comes_before_the_panels(string rule, CoolantKind? picked, bool backup, CoolantKind first, CoolantKind? then)
    {
        Assert.Equal(new CoolantPlan(first, then), CoolantPlan.For(rule, picked, backup));
        Assert.Equal(rule == "either", CoolantPlan.Chosen(rule));
    }

    [Fact]
    public void A_new_drive_takes_the_ice_joined_to_it_before_the_hydrogen_aboard()
    {
        Assert.Equal(CoolantKind.Ice, CoolantPlan.Found(ice: true, hydrogen: true));
        Assert.Equal(CoolantKind.Hydrogen, CoolantPlan.Found(ice: false, hydrogen: true));
        Assert.Null(CoolantPlan.Found(ice: false, hydrogen: false));
        Assert.All(Enum.GetValues<CoolantKind>(), k => Assert.Equal(k, CoolantPlan.Named(CoolantPlan.Name(k))));
    }
}
