using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class HeatTests
{
    private static readonly WormholeConfig Rules = new WormholeConfig().For(DriveSize.Industrial); // (its heat is what the rules say, and 10 degrees a second go)
    private static readonly CoreHeat Core = new(Rules);
    private const double Dt = 1 / 60.0;

    [Fact]
    public void Cooled_it_takes_as_long_as_the_jump_was_far()
    {
        Assert.Equal(1150, Core.ToOpen(2000));
        var state = new HeatState(Core.ToOpen(2000));
        double t = 0, used = 0;
        while (state.Hot)
        {
            double wanted = Core.Wanted(state, Dt);
            used += wanted;
            state = Core.Step(state, wanted, Dt, out bool critical);
            Assert.False(critical || state.Overloading);
            t += Dt;
        }
        Assert.InRange(t, 114, 116);
        Assert.Equal(1150, used, 1);
    }

    [Theory]
    [InlineData(10), InlineData(500), InlineData(2000), InlineData(100_000)]
    public void Left_alone_it_runs_away_but_never_in_under_a_minute(double km)
    {
        var state = new HeatState(Core.ToOpen(km));
        Assert.True(state.Degrees < Rules.CriticalHeat);
        double t = 0, first = 0;
        bool critical = false;
        while (!critical && t < 1000)
        {
            state = Core.Step(state, 0, Dt, out critical);
            if (t == 0)
                first = Core.Left(state)!.Value;
            t += Dt;
        }
        Assert.InRange(t, 60, 120);
        Assert.Equal(t, first, 0.2);
        Assert.True(state.Tripped && !state.Overloading);
        // Where nothing blows up it cools by itself, slowly, and is then ready again.
        for (t = 0; state.Hot && t < 2000; t++)
            state = Core.Step(state, 0, 1, out critical);
        Assert.InRange(t, 700, 900);
        Assert.Equal(default, state);
    }

    [Fact]
    public void Coolant_that_comes_late_still_saves_it_and_too_little_only_slows_it()
    {
        var state = new HeatState(1200);
        for (double t = 0; t < 50; t += Dt)
            state = Core.Step(state, 0, Dt, out _);
        Assert.True(state.Overloading && state.Degrees > 1500);
        HeatState half = state, full = state;
        for (double t = 0; t < 10; t += Dt)
        {
            half = Core.Step(half, Core.Wanted(half, Dt) / 2, Dt, out _);
            full = Core.Step(full, Core.Wanted(full, Dt), Dt, out _);
        }
        Assert.True(half.Overloading && full.Degrees < half.Degrees);
        Assert.False(full.Overloading);
    }

    [Fact]
    public void One_drive_works_on_a_ship()
    {
        Assert.Equal("b", OneDrive.Active([new("a", true, false, 10), new("b", false, true, 0)]));   // hot, though switched off
        Assert.Equal("b", OneDrive.Active([new("a", true, false, 10), new("b", true, false, 20)]));  // has charged the most
        Assert.Equal("a", OneDrive.Active([new("b", true, false, 0), new("a", true, false, 0)]));    // both new: always the same one
        Assert.Equal("a", OneDrive.Active([new("a", true, false, 0), new("b", false, false, 500)])); // the other is off
        Assert.Null(OneDrive.Active([new("a", false, false, 0)]));
    }

    [Fact]
    public void A_docked_crafts_small_drive_does_not_push_the_ships_own_aside()
    {
        var world = new WormholeConfig();
        OneDrive.Candidate Of(string id, DriveSize size, double stored, double metres, bool busy = false) =>
            new(id, true, busy, stored, world.For(size).LetsThrough(metres), world.For(size).Drive.MaxKm);
        Assert.False(world.For(DriveSize.Performance).LetsThrough(70));
        Assert.True(world.For(DriveSize.Industrial).LetsThrough(70));
        Assert.Equal("ship", OneDrive.Active([Of("craft", DriveSize.Performance, 0.8, 70), Of("ship", DriveSize.Industrial, 0.19, 70)]));   // just back from its longest jump
        Assert.Equal("ship", OneDrive.Active([Of("craft", DriveSize.Performance, 0.8, 30), Of("ship", DriveSize.Military, 0, 30)]));         // it fits through both: the one that reaches further
        Assert.Equal("ship", OneDrive.Active([Of("craft", DriveSize.PrototechMilitary, 18, 500), Of("ship", DriveSize.Military, 1, 500, busy: true)])); // a busy one still comes first
        Assert.Equal("craft", OneDrive.Active([Of("craft", DriveSize.Industrial, 3, 70), Of("ship", DriveSize.Industrial, 1, 70)]));        // equals: the most charge, as ever
    }

    [Theory]
    [InlineData("everyone", false, true), InlineData("Faction ", false, false), InlineData("faction", true, true), InlineData("private", true, false), InlineData("nonsense", false, true), InlineData(null, false, true)]
    public void Who_shares_a_tunnel(string? rule, bool allied, bool together) => Assert.Equal(together, Sharing.Together(rule!, allied));
}

public class DriveSizeTests
{
    [Fact]
    public void The_small_drive_has_limits_of_its_own()
    {
        WormholeConfig rules = new WormholeConfig().Sane(), small = rules.For(DriveSize.Small);
        Assert.Equal((500, 12, 100), (small.Drive.MaxKm, small.Drive.ChargeMW, small.MaxMouthMetres));
        Assert.True(new PowerPrice(small).ToOpen(500, 50) < new PowerPrice(rules.For(DriveSize.Large)).ToOpen(500, 50));
        Assert.Equal(new PowerPrice(rules).ToOpenGate(500, 50), new PowerPrice(small).ToOpenGate(500, 50)); // (a gate costs what it costs)
        Assert.True(new PowerPrice(small).Store() >= new PowerPrice(small).ToOpen(500, 100));
        Assert.Equal(440, new CoreHeat(small).ToOpen(500), 6);
        Assert.Equal((80, 12), rules.For(DriveSize.Station) is var station ? (station.Drive.ChargeMW, station.Drive.CapacitorMWh) : default);
    }

    [Fact]
    public void Each_newer_drive_has_its_rules_in_one_place()
    {
        WormholeConfig rules = WormholeConfig.Parse("""{ "PerformanceDrive": { "MaxKm": 700, "ChargeMW": -3 }, "PrototechIndustrialDrive": { "CoolingPerSecond": 33 } }"""), drive = rules.For(DriveSize.Performance);
        Assert.Equal((700, 0.1, 0.8), (drive.Drive.MaxKm, drive.Drive.ChargeMW, drive.Drive.CapacitorMWh)); // (what isn't in the file is as the mod has it, what is too small as small as it goes)
        Assert.Equal((33, 1875), (rules.For(DriveSize.PrototechIndustrial).Drive.CoolingPerSecond, rules.For(DriveSize.PrototechIndustrial).Drive.MaxKm));
        Assert.Equal(new WormholeConfig().PerformanceDrive, WormholeConfig.Parse("""{ "PerformanceDrive": null }""").PerformanceDrive);
        Assert.Equal((300, 20), WormholeConfig.Parse("""{ "IndustrialDrive": { "MaxKm": 300 } }""").For(DriveSize.Industrial) is var industrial ? (industrial.Drive.MaxKm, industrial.Drive.ChargeMW) : default);
        Assert.Equal(rules.IndustrialDrive, WormholeConfig.Parse(rules.ToJson()).IndustrialDrive);
    }

    [Fact]
    public void The_performance_drive_does_what_the_small_one_did()
    {
        WormholeConfig rules = new WormholeConfig().Sane();
        Assert.Equal(rules.For(DriveSize.Small).ToJson(), rules.For(DriveSize.Performance).ToJson());
    }

    [Fact]
    public void The_military_drive_does_what_the_large_one_did()
    {
        WormholeConfig rules = WormholeConfig.Parse("""{ "MilitaryDrive": { "MaxKm": 3000, "ChargeMW": 33 } }""");
        Assert.Equal(rules.For(DriveSize.Large), rules.For(DriveSize.Military));
        Assert.Equal((3000, 33), (rules.For(DriveSize.Large).Drive.MaxKm, rules.For(DriveSize.Large).Drive.ChargeMW));
    }

}

public class GatePlaceTests
{
    [Fact]
    public void A_gate_stands_where_its_sliders_put_it()
    {
        var at = new Keen.VRage.Library.Mathematics.Vector3D(1000, 0, 0);
        (var centre, var axis) = new GatePlace(10, 20, 30, 0).From(at, Keen.VRage.Library.Mathematics.Quaternion.Identity);
        Assert.True((centre - new Keen.VRage.Library.Mathematics.Vector3D(1010, 20, -30)).Length() < 1e-4 && (axis - new Keen.VRage.Library.Mathematics.Vector3D(0, 0, -1)).Length() < 1e-6);
        (_, axis) = new GatePlace(0, 0, 0, 90).From(at, Keen.VRage.Library.Mathematics.Quaternion.Identity);
        Assert.True((axis - new Keen.VRage.Library.Mathematics.Vector3D(-1, 0, 0)).Length() < 1e-6, "turned to the left, as the angle grows");
        Assert.Equal(new GatePlace(100, -100, 0, 180), new GatePlace(1e9f, -500, float.NaN, 360).Sane());
        Assert.True(default(GatePlace).Untouched);
    }
}
