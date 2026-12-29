using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Gates between players' stations reach any sector, and past them all, unless a server says how far. What they take grows with the way.</summary>
public class FarGateTests
{
    private static readonly WormholeConfig Defaults = new();
    private static readonly CoreHeat Core = new(Defaults.For(DriveSize.Station));
    private static readonly double[] Far = [100, 1000, 3000, 3300, 4000, 8000, 14_172, 60_000, 88_000, 100_000, 1_000_000];

    [Theory]
    [InlineData("{}", 0)]
    [InlineData("""{ "FileVersion": 27, "StationMaxKm": 4000 }""", 4000)] // (what stands in a server's file stays)
    [InlineData("""{ "StationMaxKm": 0 }""", 0)]
    [InlineData("""{ "StationMaxKm": -5 }""", 0)]
    [InlineData("""{ "StationMaxKm": 0.01 }""", 0.1)]
    [InlineData("""{ "StationMaxKm": 250000 }""", 250_000)]
    [InlineData("""{ "StationMaxKm": 1e12 }""", 10_000_000)]
    public void A_server_says_how_far_gates_reach_and_else_there_is_no_limit(string file, double km)
    {
        WormholeConfig rules = WormholeConfig.Parse(file);
        Assert.Equal(km, rules.StationMaxKm);
        Assert.Equal(km > 0 ? km : double.PositiveInfinity, rules.GateReachKm);
        // (Its drives don't hear every opening in the world for that, and no panel is told of a distance without end.)
        Assert.Equal(km > 0 ? km : 4000, rules.GateHearsKm);
        Assert.All(new[] { DriveSize.Station, DriveSize.StationCage, DriveSize.StationVessel }, size => Assert.True(double.IsFinite(rules.For(size).Drive.MaxKm)));
        Assert.DoesNotContain("Km\": \"", rules.ToJson());
        Assert.Equal(rules, WormholeConfig.Parse(rules.ToJson()));
    }

    [Fact]
    public void A_longer_gate_always_takes_more_power_and_more_coolant()
    {
        var price = new PowerPrice(Defaults);
        double[] opens = Far.Select(km => price.ToOpenGate(km, 50)).ToArray(), holds = Far.Select(km => price.ToHoldGate(km, 50)).ToArray();
        double[] heats = Far.Select(km => Core.OpenedGate(km, 50) is var h ? h.Degrees * h.Load : 0).ToArray(), cools = Far.Select(km => Core.HoldingGate(km) * Core.GateLoad(km, 50)).ToArray();
        foreach (double[] cost in new[] { opens, holds, heats, cools })
            for (int i = 1; i < cost.Length; i++)
                Assert.True(cost[i] > cost[i - 1], $"{Far[i]} km costs {cost[i]}, {Far[i - 1]} km {cost[i - 1]}");
        // In step with the way: each 1,000 km adds the same.
        Assert.Equal(cools[^1] - cools[^2], 900 * (cools[1] - cools[0]) / 0.9, 3);
        Assert.Equal(heats[^1] - heats[^2], 900 * (heats[1] - heats[0]) / 0.9, 3);
    }

    [Fact]
    public void No_gate_is_too_long_for_its_cores_to_bear_or_for_coolant_to_keep_up_with()
    {
        Assert.All(Far, km => Assert.True(Core.OpenedGate(km, 200).Degrees <= 0.9 * Defaults.CriticalHeat && Core.HoldingGate(km) < Defaults.StationCoolingPerSecond));
        // As ever where no core was at its limit.
        Assert.Equal(Core.Opened(3000, 50), Core.OpenedGate(3000, 50));
        Assert.Equal(Core.Load(50), Core.GateLoad(4000, 50));
    }

    /// <summary>Opened and then held for an hour, with all the coolant it asks for: that is used which the panel says, no matter how far.</summary>
    [Theory]
    [InlineData(1000), InlineData(4000), InlineData(14_172), InlineData(200_000)]
    public void A_gates_coolant_is_what_its_opening_and_its_hours_take(double km)
    {
        const double step = 0.1;
        HeatState state = Core.OpenedGate(km, 50) is var opened ? opened with { Degrees = opened.Degrees / 2 } : default; // (one of its two drives)
        double running = Core.HoldingGate(km) / 2, load = Core.GateLoad(km, 50), expected = state.Degrees * state.Load + 3600 * running * load, used = 0;
        for (int i = 0; i < 3600 / step; i++)
        {
            state = CoreHeat.Mixed(state, running * step, load);
            double wanted = Core.Wanted(state, step, running);
            used += wanted * state.Load;
            state = Core.Step(state, wanted, step, out bool critical, running);
            Assert.False(critical || state.Overloading);
        }
        Assert.Equal(0, state.Degrees, 6);
        Assert.Equal(1, used / expected, 6);
    }

    [Fact]
    public void A_ships_core_mixes_nothing_new_in()
    {
        var hot = new HeatState(700, Load: 0.8);
        Assert.Equal(0.8, CoreHeat.Mixed(hot, 3, 0.8).Load, 12);
        Assert.Equal((0.0, 1.3), (CoreHeat.Mixed(default, 0, 1.3).Degrees, CoreHeat.Mixed(default, 0, 1.3).Load));
    }

    [Fact]
    public void The_failsafe_says_how_long_a_core_has_until_it_steps_in()
    {
        var core = new CoreHeat(Defaults.For(DriveSize.Station));
        Assert.Null(core.ShutsIn(new HeatState(900)));
        HeatState state = new(900);
        double seconds = 0, said = 0;
        for (; !core.MustShut(state); seconds += 0.1)
        {
            state = core.Step(state, 0, 0.1, out bool critical, core.HoldingGate(14_000));
            Assert.False(critical);
            if (seconds == 0)
                said = core.ShutsIn(state)!.Value;
        }
        Assert.Equal(said, seconds, 0.3);
        Assert.InRange(seconds, 10, 2 * Defaults.OverloadSeconds);
    }

    /// <summary>Between stations low over the two planets of the survival world and places in any direction, near and far.</summary>
    [Fact]
    public void Gates_lead_round_planets_both_ways()
    {
        const double room = 1000 + 25;
        var chance = new Random(11);
        int bent = 0;
        for (int i = 0; i < 3000; i++)
        {
            PlanetReach over = SurvivalWorld.Planets[i % SurvivalWorld.Planets.Count];
            Vector3D a = over.Centre + SurvivalWorld.Direction(chance) * (over.GravityRadius + room + 100 + 100_000 * chance.NextDouble()), b = a + SurvivalWorld.Direction(chance) * (1e5 + 14e6 * chance.NextDouble());
            if (WayRound.Find(a, b, room, SurvivalWorld.Planets) is not { } way)
            {
                Assert.Contains(SurvivalWorld.Planets, p => (b - p.Centre).Length() < p.GravityRadius + room || (a - p.Centre).Length() < p.GravityRadius + room);
                continue;
            }
            WayRound there = WayRound.Along(a, b, way.Bends), back = WayRound.Along(b, a, WayRound.Back(way.Bends));
            bent += way.Bends.Count > 0 ? 1 : 0;
            Assert.Equal(there.Distance, back.Distance, 0.01);
            for (int k = 0; k <= 20; k++)
            {
                double at = there.Distance * k / 20;
                Vector3D here = there.At(at);
                Assert.True((here - back.At(back.Distance - at)).Length() < 1, $"way {i}: another way back at {k} of 20");
                Assert.All(SurvivalWorld.Planets, p => Assert.True((here - p.Centre).Length() > p.GravityRadius + room - 1));
            }
        }
        Assert.InRange(bent, 100, 1500);
    }
}
