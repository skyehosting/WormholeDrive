using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What the six ship drives are for: Performance is quick and short, Military slow and far, Industrial between them; a Prototech drive does what its class does, better.</summary>
public class ShipDriveBalanceTests
{
    private static readonly WormholeConfig Rules = new WormholeConfig().Sane();
    private static readonly DriveSize[] Classes = [DriveSize.Performance, DriveSize.Industrial, DriveSize.Military], Prototechs = [DriveSize.PrototechPerformance, DriveSize.PrototechIndustrial, DriveSize.PrototechMilitary];

    public static TheoryData<DriveSize> Six => new([.. Classes, .. Prototechs]);

    private static DriveRules Of(DriveSize size) => Rules.For(size).Drive;

    private static void Climbs(IEnumerable<double> values, string what)
    {
        double[] all = [.. values];
        Assert.True(all.Zip(all.Skip(1)).All(p => p.First < p.Second), $"{what}: {string.Join(", ", all)}");
    }

    [Fact]
    public void From_class_to_class_drives_reach_further_and_are_slower()
    {
        foreach (DriveSize[] line in new[] { Classes, Prototechs })
        {
            Climbs(line.Select(d => Of(d).MaxKm), "reach");
            Climbs(line.Select(d => Of(d).MaxWormholeMetres), "size");
            Climbs(line.Select(d => Rules.For(d).TripSeconds(1000)), "trip");
            Climbs(line.Select(d => Of(d).CapacitorMWh / Of(d).ChargeMW), "time to charge");
            Climbs(line.Select(d => 1 / Of(d).CoolingPerSecond), "time to cool");
            Climbs(line.Select(d => Of(d).PowerFactor), "power");
        }
    }

    [Fact]
    public void A_prototech_drive_is_better_than_its_class_in_everything_but_its_price()
    {
        foreach ((DriveSize plain, DriveSize proto) in Classes.Zip(Prototechs))
        {
            (DriveRules a, DriveRules b) = (Of(plain), Of(proto));
            Assert.All(new[] { b.MaxKm / a.MaxKm, b.ChargeMW / a.ChargeMW, b.MaxWormholeMetres / a.MaxWormholeMetres, b.CoolingPerSecond / a.CoolingPerSecond }, better => Assert.Equal(1.5, better, 9));
            Assert.Equal(0.9, b.PowerFactor / a.PowerFactor, 9);
            Assert.InRange(b.SecondsPer1000Km / a.SecondsPer1000Km, 0.8, 0.86);
            Assert.True(b.CapacitorMWh >= 1.5 * a.CapacitorMWh - 1e-9);
            Assert.Equal(a.HeatFactor, b.HeatFactor); // (as hot for every kilometre)
        }
    }

    /// <summary>Its longest jump out of the cold, open for as long as a pilot can set it: hot, but never critical while there is coolant.</summary>
    [Theory, MemberData(nameof(Six))]
    public void A_full_jump_never_makes_a_cold_core_critical(DriveSize size)
    {
        WormholeConfig rules = Rules.For(size);
        var core = new CoreHeat(rules);
        double km = rules.Drive.MaxKm;
        Assert.True(JumpQuote.For(rules, km, 60, 0).Heat.Degrees < rules.CriticalHeat); // (all of its heat at once, as if nothing cooled it meanwhile)
        HeatState state = core.Opened(km, 60);
        double hottest = state.Degrees;
        for (double t = 0; t < 3600 && state.Hot; t += 0.1)
        {
            double running = t is >= 10 && t < 10 + rules.MaxOpenSeconds ? core.Holding(km) : 0;
            state = core.Step(state, core.Wanted(state, 0.1, running), 0.1, out bool critical, running);
            Assert.False(critical);
            hottest = Math.Max(hottest, state.Degrees);
        }
        Assert.False(state.Hot);
        Assert.True(hottest < 0.95 * rules.CriticalHeat, $"{hottest:0} degrees");
    }

    /// <summary>What a drive stores and how wide it opens belong together: a full one makes its widest wormhole over its longest jump, and holds little more than that.</summary>
    [Theory, MemberData(nameof(Six))]
    public void A_full_drive_makes_its_widest_wormhole_over_its_longest_jump(DriveSize size)
    {
        WormholeConfig rules = Rules.For(size);
        double needs = JumpQuote.For(rules, rules.Drive.MaxKm, rules.MaxMouthMetres, 0).TotalKwh;
        Assert.Equal((rules.Drive.MaxWormholeMetres, 1000 * rules.Drive.CapacitorMWh), (rules.MaxMouthMetres, new PowerPrice(rules).Store()));
        Assert.InRange(1000 * rules.Drive.CapacitorMWh, 1.02 * needs, 1.5 * needs);
    }

    /// <summary>The ship each is made for can have its wormhole as wide as the slider goes.</summary>
    [Theory]
    [InlineData(DriveSize.Performance, 20), InlineData(DriveSize.Industrial, 50), InlineData(DriveSize.Military, 120)]
    [InlineData(DriveSize.PrototechPerformance, 30), InlineData(DriveSize.PrototechIndustrial, 75), InlineData(DriveSize.PrototechMilitary, 180)]
    public void A_drive_opens_five_times_as_wide_as_the_ship_it_is_made_for(DriveSize size, double shipMetres) =>
        Assert.Equal(5 * shipMetres, Rules.For(size).MouthFor(shipMetres, 5), 9);

    /// <summary>The numbers the balance was settled by, for a few ships.</summary>
    [Theory]
    [InlineData(DriveSize.Performance, 500, 8, 0.1542, 0.771, 12.00, 484.0, 0.576, 6986, 1956)]
    [InlineData(DriveSize.Performance, 500, 25, 0.3738, 1.869, 12.00, 484.0, 0.576, 12350, 3458)]
    [InlineData(DriveSize.Performance, 250, 25, 0.2355, 1.178, 12.00, 335.5, 0.399, 8560, 2397)]
    [InlineData(DriveSize.Industrial, 1250, 20, 1.4441, 4.332, 43.75, 845.0, 1.408, 19284, 5400)]
    [InlineData(DriveSize.Industrial, 1250, 70, 3.8172, 11.452, 43.75, 845.0, 1.408, 36078, 10102)]
    [InlineData(DriveSize.Industrial, 500, 25, 0.7476, 2.243, 17.50, 440.0, 0.733, 11227, 3144)]
    [InlineData(DriveSize.Military, 2000, 40, 5.0421, 12.605, 96.00, 1250.0, 2.604, 40344, 11296)]
    [InlineData(DriveSize.Military, 2000, 150, 14.0759, 35.190, 96.00, 1250.0, 2.604, 78125, 21875)]
    [InlineData(DriveSize.Military, 500, 25, 0.9345, 2.336, 24.00, 440.0, 0.917, 11227, 3144)]
    [InlineData(DriveSize.PrototechPerformance, 750, 8, 0.1959, 0.653, 15.00, 632.5, 0.502, 9129, 2556)]
    [InlineData(DriveSize.PrototechPerformance, 750, 25, 0.4734, 1.578, 15.00, 632.5, 0.502, 16139, 4519)]
    [InlineData(DriveSize.PrototechPerformance, 500, 25, 0.3364, 1.121, 12.00, 484.0, 0.384, 12350, 3458)]
    [InlineData(DriveSize.PrototechIndustrial, 1875, 20, 1.9843, 3.969, 56.25, 1182.5, 1.314, 26987, 7556)]
    [InlineData(DriveSize.PrototechIndustrial, 1875, 70, 5.2267, 10.453, 56.25, 1182.5, 1.314, 50488, 14137)]
    [InlineData(DriveSize.PrototechIndustrial, 500, 25, 0.6729, 1.346, 15.00, 440.0, 0.489, 11227, 3144)]
    [InlineData(DriveSize.PrototechMilitary, 3000, 40, 7.0805, 11.801, 120.00, 1790.0, 2.486, 57772, 16176)]
    [InlineData(DriveSize.PrototechMilitary, 3000, 150, 19.6960, 32.827, 120.00, 1790.0, 2.486, 111875, 31325)]
    [InlineData(DriveSize.PrototechMilitary, 500, 25, 0.8411, 1.402, 20.00, 440.0, 0.611, 11227, 3144)]
    public void The_numbers_are_the_ones_it_was_settled_by(DriveSize size, double km, double shipMetres, double mwh, double toCharge, double inside, double heat, double toCool, double hydrogen, double ice)
    {
        WormholeConfig rules = Rules.For(size);
        JumpQuote quote = JumpQuote.For(rules, km, Math.Max(rules.MinMouthMetres, shipMetres * rules.MouthScale), 0);
        Assert.Equal((mwh, toCharge, inside), (Math.Round(quote.TotalKwh / 1000, 4), Math.Round(60 * quote.TotalKwh / 1000 / rules.Drive.ChargeMW, 3), Math.Round(rules.InsideSeconds(km), 2)));
        Assert.Equal((heat, toCool), (Math.Round(quote.Heat.Degrees, 1), Math.Round(quote.Heat.Degrees / rules.Drive.CoolingPerSecond / 60, 3)));
        Assert.Equal((hydrogen, ice), (Math.Round(quote.Hydrogen), Math.Round(quote.Ice)));
    }

    [Fact]
    public void One_number_makes_all_travel_slower_or_quicker()
    {
        WormholeConfig slow = (Rules with { TravelTime = 4 }).Sane();
        foreach (DriveSize size in Enum.GetValues<DriveSize>())
            Assert.Equal(4 * Rules.For(size).TripSeconds(3000), slow.For(size).TripSeconds(3000), 9);
        Assert.Equal(30, Rules.For(DriveSize.Station).TripSeconds(3000), 9); // (gates as they were)
        Assert.Equal(slow.MinTripSeconds, slow.For(DriveSize.Performance).TripSeconds(1));
    }

    /// <summary>What one jump takes: seconds in the tunnel with the wait for its exit, minutes to charge what it cost, seconds until the core is cold.</summary>
    private static (double Inside, double Charge, double Cool) Jump(DriveSize size, double km, double shipMetres)
    {
        WormholeConfig rules = Rules.For(size);
        JumpQuote quote = JumpQuote.For(rules, km, Math.Max(rules.MinMouthMetres, shipMetres * rules.MouthScale), 0);
        return (rules.InsideSeconds(km), 60 * quote.TotalKwh / 1000 / rules.Drive.ChargeMW, quote.Heat.Degrees / rules.Drive.CoolingPerSecond);
    }

    /// <summary>What the classes were made for, on the very same trip with the very same ship. (No trip is shorter than its exit takes to open: on a short one all are as quick.)</summary>
    [Theory]
    [InlineData(250, 8), InlineData(250, 25), InlineData(250, 40), InlineData(500, 8), InlineData(500, 25), InlineData(500, 40), InlineData(1250, 25), InlineData(1250, 40), InlineData(1250, 100)]
    public void On_the_same_trip_a_lighter_class_is_through_charged_and_cold_sooner(double km, double shipMetres)
    {
        foreach (DriveSize[] line in new[] { Classes, Prototechs })
        {
            var jumps = line.Where(d => Of(d).MaxKm >= km && Rules.For(d).LetsThrough(shipMetres)).Select(d => Jump(d, km, shipMetres)).ToList();
            Assert.True(jumps.Count >= 2);
            foreach ((var light, var heavy) in jumps.Zip(jumps.Skip(1)))
            {
                Assert.True(light.Inside <= heavy.Inside && light.Charge <= heavy.Charge && light.Cool <= heavy.Cool, $"{light} against {heavy}");
                if (km >= 500)
                    Assert.True(light.Inside < heavy.Inside && light.Charge < heavy.Charge && light.Cool < heavy.Cool, $"{light} against {heavy}");
            }
        }
        foreach ((DriveSize plain, DriveSize proto) in Classes.Zip(Prototechs).Where(p => Of(p.First).MaxKm >= km && Rules.For(p.First).LetsThrough(shipMetres)))
        {
            (var its, var twins) = (Jump(proto, km, shipMetres), Jump(plain, km, shipMetres));
            Assert.True(its.Charge < twins.Charge && its.Cool < twins.Cool, $"{its} against {twins}");
            // (Quicker too, but where the exit holds both up: up to 500 km that is so for a Performance.)
            Assert.True(its.Inside < twins.Inside || twins.Inside <= Rules.CueFor(MouthCycle.ShipOpeningSeconds).Lead && its.Inside == twins.Inside, $"{its} against {twins}");
        }
    }

    /// <summary>Each at its own longest jump, for the width of ship it is made for.</summary>
    [Fact]
    public void A_drives_own_longest_jump_takes_by_far_longer_from_class_to_class()
    {
        double[] widths = [25, 60, 75];
        foreach (DriveSize[] line in new[] { Classes, Prototechs })
        {
            var jumps = line.Zip(widths).Select(d => Jump(d.First, Of(d.First).MaxKm, d.Second)).ToList();
            foreach ((var light, var heavy) in jumps.Zip(jumps.Skip(1)))
                Assert.True(heavy.Inside > 2 * light.Inside && heavy.Charge > 1.9 * light.Charge && heavy.Cool > 1.8 * light.Cool, $"{light} against {heavy}");
        }
    }

    /// <summary>What a drive's panel says of the time inside is what the trip runner gives the first ship through.</summary>
    [Theory]
    [InlineData(100, 12), InlineData(500, 12), InlineData(750, 18)]
    public void The_wait_for_the_exit_is_counted(double km, double seconds)
    {
        WormholeConfig rules = (Rules with { PerformanceDrive = Rules.PerformanceDrive with { MaxKm = 750 } }).For(DriveSize.Performance);
        Assert.Equal(seconds, rules.InsideSeconds(km), 9);
        var cue = rules.CueFor(MouthCycle.ShipOpeningSeconds);
        Assert.Equal(seconds, cue.Inside(rules.TripSeconds(km), -1), 9);                    // (an exit that waits until somebody is in there)
        Assert.Equal(Math.Max(rules.TripSeconds(km), 11.5), cue.Inside(rules.TripSeconds(km), 0.5), 9); // (one that began to open as the ship began to go in)
        Assert.Equal(rules.TripSeconds(km), cue.Inside(rules.TripSeconds(km), 30));          // (the next ship finds it open)
        Assert.Equal(rules.TripSeconds(km), (rules with { ExitOpensLate = false }).InsideSeconds(km));
    }

    /// <summary>For testing trips are quick, and what the server has set for them isn't touched.</summary>
    [Fact]
    public void Quick_trips_leave_the_travel_time_alone()
    {
        WormholeConfig own = Rules with { TravelTime = 3 }, quick = DebugRules.Set(own, "QuickTrips", true);
        Assert.Equal((false, true, 3), (DebugRules.Read(own, "QuickTrips"), DebugRules.Read(quick, "QuickTrips"), quick.TravelTime));
        Assert.Equal(own.For(DriveSize.Military).TripSeconds(2000) / 4, quick.For(DriveSize.Military).TripSeconds(2000), 9);
        Assert.Equal(own, DebugRules.Set(WormholeConfig.Parse(quick.ToJson()), "QuickTrips", false)); // (also after a restart)
        Assert.False(DebugRules.Read(Rules with { TravelTime = 0.5 }, "QuickTrips"));
    }

    /// <summary>How long it takes over a way, in seconds, with the waits between its jumps.</summary>
    private static (double Seconds, int Jumps) Way(DriveSize size, double km, double shipMetres)
    {
        int jumps = (int)Math.Ceiling(km / Of(size).MaxKm);
        var one = Jump(size, km / jumps, shipMetres);
        return (jumps * one.Inside + (jumps - 1) * Math.Max(60 * one.Charge, one.Cool), jumps);
    }

    /// <summary>A place at the end of a Military's reach costs the others jumps with waits between: there the slow drive is the quick one. Over a very
    /// long way all take about as long, and it still has the fewest jumps.</summary>
    [Fact]
    public void Over_a_long_way_the_far_reaching_drives_are_there_first()
    {
        foreach (DriveSize[] line in new[] { Classes, Prototechs })
        {
            Climbs(Enumerable.Reverse(line).Select(d => Way(d, Of(line[^1]).MaxKm, 25).Seconds), "to the end of its reach");
            Climbs(Enumerable.Reverse(line).Select(d => (double)Way(d, 6000, 40).Jumps), "jumps");
            double[] far = [.. line.Select(d => Way(d, 6000, 40).Seconds)];
            Assert.Equal(far.Min(), far[^1]);
            Assert.InRange(far.Max() / far.Min(), 1, 1.25);
        }
        Assert.All(Classes.Zip(Prototechs), pair => Assert.True(Way(pair.Second, 6000, 40).Seconds < 0.65 * Way(pair.First, 6000, 40).Seconds));
    }

    /// <summary>The first two ship drives do what the ones that took their place do.</summary>
    [Fact]
    public void The_older_drives_keep_up_with_the_newer_ones() =>
        Assert.Equal((Rules.For(DriveSize.Performance), Rules.For(DriveSize.Military)), (Rules.For(DriveSize.Small), Rules.For(DriveSize.Large)));
}
