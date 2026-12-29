using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class PriceTests
{
    private static readonly WormholeConfig Defaults = new WormholeConfig().Sane();
    private static readonly PowerPrice Price = new(Defaults);

    [Fact]
    public void The_longest_ship_jump_fits_in_a_full_drive() =>
        Assert.InRange(Price.ToOpen(Defaults.Drive.MaxKm, 60), 2500, 1000 * Defaults.Drive.CapacitorMWh);

    [Fact]
    public void Far_costs_more_than_twice_near_and_big_costs_more_than_small()
    {
        Assert.True(Price.ToOpen(2000, 60) > 2 * Price.ToOpen(1000, 60) - 1000 * Defaults.OpenBaseMWh);
        Assert.Equal(Math.Pow(4, Defaults.OpenSizeExponent), Price.ToOpen(500, 240) / Price.ToOpen(500, 60), 6);
    }

    [Fact]
    public void The_costs_in_the_config_are_the_ones_the_blocks_are_made_with()
    {
        string root = AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar + "tests" + Path.DirectorySeparatorChar)[0];
        using var made = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tools", "content", "recipes.json")));
        foreach (DriveSize size in Enum.GetValues<DriveSize>())
        {
            var drive = made.RootElement.GetProperty(size.IsStation() && size != DriveSize.Station ? "StationMachine" : size.ToString());
            Dictionary<string, int> Of(string part) => drive.GetProperty(part).EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
            Assert.Equal(new DriveRecipe { Needed = Of("critical"), Finishing = Of("optional") }, Defaults.Recipes.For(size));
        }
    }

    [Fact]
    public void The_newer_station_drives_cost_what_the_server_says_and_work_a_little_sooner()
    {
        Assert.Equal(118 / 166.0, Share(Defaults.Recipes.For(DriveSize.StationCage)), 6);
        Recipes own = WormholeConfig.Parse("""{ "Recipes": { "Station": { "Needed": { "Ultra-Resistant Plate": 90, "Motor": 10 } } } }""").Recipes;
        foreach (DriveSize machine in new[] { DriveSize.StationCage, DriveSize.StationVessel, DriveSize.StationWall })
        {
            Assert.Equal(Total(own.For(DriveSize.Station)), Total(own.For(machine)));
            Assert.InRange(Share(own.For(machine)), 0.68, 0.75);
        }
        Recipes few = WormholeConfig.Parse("""{ "Recipes": { "Station": { "Needed": { "Motor": 10 } } } }""").Recipes;
        Assert.Equal(few.Station, few.For(DriveSize.StationVessel)); // (no plates in it that could finish it)

        static int Total(DriveRecipe r) => r.Needed.Values.Sum() + r.Finishing.Values.Sum();
        static double Share(DriveRecipe r) => (double)r.Needed.Values.Sum() / Total(r);
    }

    [Fact]
    public void A_server_can_change_what_a_drive_costs()
    {
        WormholeConfig c = WormholeConfig.Parse("""{ "Recipes": { "Small": { "Needed": { "steel plate": 30, "Unobtainium": 5, "Motor": -2 } }, "Large": { "Needed": {} } } }""");
        Assert.Equal(30, Assert.Single(c.Recipes.Small.Needed).Value);
        Assert.Equal("Steel Plate", c.Recipes.Small.Needed.Keys.Single());
        Assert.Equal(Defaults.Recipes.Large, c.Recipes.Large);
        Assert.Equal(Defaults.Recipes.Station, c.Recipes.Station);
        Assert.Equal(c.Recipes, WormholeConfig.Parse(c.ToJson()).Recipes);
    }

    [Fact]
    public void A_gate_to_the_next_sector_takes_a_lot_to_hold_but_one_large_reactor_is_enough() =>
        Assert.InRange(Price.ToHoldGate(4000, Defaults.GateDefaultMetres), 25_000, 160_000);

    [Fact]
    public void A_full_drive_can_open_a_gate_to_the_next_sector() =>
        Assert.True(Price.ToOpenGate(4000, Defaults.GateDefaultMetres) < 1000 * Defaults.For(DriveSize.Station).Drive.CapacitorMWh);

    [Fact]
    public void A_config_survives_being_written_and_read() => Assert.Equal(Defaults, WormholeConfig.Parse(Defaults.ToJson()));

    [Fact]
    public void Missing_settings_keep_their_defaults_and_comments_are_allowed() =>
        Assert.Equal(Defaults with { ShipMinKm = 50 }, WormholeConfig.Parse("{ /* short */ \"shipMinKm\": 50, }"));

    [Fact]
    public void Nonsense_is_brought_back_into_range()
    {
        WormholeConfig c = WormholeConfig.Parse("""{ "MilitaryDrive": { "MaxKm": -5, "SecondsPer1000Km": 0 }, "ShipMinKm": 900, "TravelTime": -1, "MinExitSpeed": 99999, "MinMouthMetres": 900, "MaxMouthMetres": 10 }""");
        WormholeConfig large = c.For(DriveSize.Large);
        Assert.Equal((1, 1, 0.1, 0.01, 300), (large.Drive.MaxKm, large.ShipMinKm, large.Drive.SecondsPer1000Km, c.TravelTime, c.MinExitSpeed));
        Assert.True(c.MaxMouthMetres >= c.MinMouthMetres);
    }

    [Fact]
    public void News_arrives_as_it_was_sent()
    {
        var sent = new News { Mouth = new MouthNews(7, new Spot(1e9 + 0.125, -2, 3), new Spot(0, 0, -1), 12.5, MouthKind.Exit, 0.5, double.PositiveInfinity) };
        Assert.Equal(sent, News.Parse(sent.ToJson()));
        Assert.DoesNotContain("Ride", sent.ToJson());
    }

    [Theory]
    [InlineData("""{}""", false)]
    [InlineData("""{"Debug": true}""", true)]
    [InlineData("""{"FileVersion": 6, "InstantCharge": true}""", false)]
    [InlineData("""{"FileVersion": 6, "InstantCharge": null}""", false)]
    public void Debug_is_off_unless_the_server_says_so(string json, bool on) => Assert.Equal(on, WormholeConfig.Parse(json).Debug);

    [Fact]
    public void Every_rule_the_panel_shows_can_be_switched_both_ways()
    {
        foreach (string name in DebugRules.Names)
            foreach (bool on in new[] { true, false, true })
                Assert.Equal(on, DebugRules.Read(WormholeConfig.Parse(DebugRules.Set(Defaults, name, on).ToJson()), name));
        Assert.Same(Defaults, DebugRules.Set(Defaults, nameof(WormholeConfig.CriticalExplodes), true));
        Assert.Same(Defaults, DebugRules.Set(Defaults, "Nonsense", true));
    }

    [Fact]
    public void An_unknown_alarm_is_the_klaxon_and_every_file_is_there()
    {
        Assert.Equal("Klaxon", AlarmSounds.Find(null).Name);
        Assert.Equal("Siren", AlarmSounds.Find("siren").Name);
        string root = AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar + "tests" + Path.DirectorySeparatorChar)[0];
        Assert.All(AlarmSounds.All.Where(a => !a.FromGame), a => Assert.True(File.Exists(Path.Combine(root, "Sounds", a.Source + ".ogg")), a.Source));
    }

    [Fact]
    public void What_stands_behind_an_opening_is_not_in_there()
    {
        var way = new Vector3D(0, 0, -1);
        var ship = new Vector3D(0, 0, -60);
        Assert.True(Behind.SeenThrough(new Vector3D(0, 0, 100), ship, way, 50, aboard: false));        // looking in from in front
        Assert.False(Behind.SeenThrough(new Vector3D(200, 0, 40), ship, way, 50, aboard: false));      // past the edge
        Assert.False(Behind.SeenThrough(new Vector3D(0, 0, -200), ship, way, 50, aboard: false));      // from behind, as ever
        Assert.True(Behind.SeenThrough(new Vector3D(0, 0, -20), ship, way, 50, aboard: true));         // in the tunnel already
    }

    [Theory]
    [InlineData(500, 168), InlineData(2000, 168), InlineData(2000, 1000), InlineData(10, 20)]
    public void A_full_station_drive_can_always_open_the_gate_it_is_set_to(double km, double mouth)
    {
        double needs = Price.ToOpen(km, mouth);
        Assert.True(Price.GateStore(needs) >= Math.Max(needs, 1000 * Defaults.Drive.CapacitorMWh));
    }

    [Fact]
    public void With_nothing_set_a_drive_holds_what_the_rules_say() =>
        Assert.Equal((22_000, 22_000, 22_000), (Price.GateStore(0), Price.GateStore(double.NaN), new PowerPrice(Defaults.For(DriveSize.Military)).Store()));

    /// <summary>However a server prices its wormholes, no drive is sold that can't do what it says of itself.</summary>
    [Theory]
    [InlineData(1, 1), InlineData(5, 1), InlineData(1, 0.01), InlineData(20, 0)]
    public void A_ships_drive_always_holds_its_widest_wormhole_over_its_longest_jump(double dearer, double store)
    {
        foreach (DriveSize size in Enum.GetValues<DriveSize>().Where(s => !s.IsStation()))
        {
            DriveRules own = Defaults.For(size).Drive;
            WormholeConfig rules = Defaults.For(size) with { Drive = own with { PowerFactor = own.PowerFactor * dearer, CapacitorMWh = own.CapacitorMWh * store } };
            double holds = new PowerPrice(rules).Store();
            Assert.True(holds >= JumpQuote.For(rules, own.MaxKm, rules.MaxMouthMetres, 0).TotalKwh && double.IsFinite(holds), $"{size}: {holds}");
            Assert.True(holds >= 1000 * rules.Drive.CapacitorMWh);
        }
    }
}

public class WormholeSizeTests
{
    private static readonly WormholeConfig World = new WormholeConfig().Sane(), Industrial = World.For(DriveSize.Industrial);

    [Theory]
    [InlineData(20, 0, 50), InlineData(20, 2.5, 50), InlineData(20, 4, 80), InlineData(20, 5, 100)]
    [InlineData(20, 1, 50), InlineData(20, 99, 100), InlineData(20, double.NaN, 50), InlineData(20, -3, 50)] // (nobody gets less than the rules give, or more than they allow)
    [InlineData(3, 0, 20), InlineData(0, 5, 20)]                                                             // (and none is smaller than the smallest)
    [InlineData(80, 2.5, 200), InlineData(80, 5, 250), InlineData(100, 2.5, 250), InlineData(160, 2.5, 250)]  // (the drive's own limit)
    public void A_wormhole_is_as_wide_as_its_pilot_wants_as_far_as_the_drive_can(double ship, double scale, double metres) =>
        Assert.Equal(metres, Industrial.MouthFor(ship, scale), 9);

    [Fact]
    public void Whatever_ship_a_drive_opens_for_goes_through()
    {
        foreach (DriveSize size in Enum.GetValues<DriveSize>())
            foreach (WormholeConfig world in new[] { World, (World with { MouthScale = 1.1 }).Sane(), (World with { MouthScale = 4, MaxMouthScale = 2 }).Sane(), (World with { MaxMouthMetres = 90 }).Sane() })
                for (double ship = 1; ship < 1200; ship += 7.3)
                    foreach (double scale in new[] { 0, 2.5, 3.7, 5 })
                    {
                        WormholeConfig rules = world.For(size);
                        if (rules.LetsThrough(ship))
                            Assert.True(rules.MouthFor(ship, scale) >= ship * Math.Min(1.5, rules.MouthScale) - 1e-6, $"{size}, {ship} m, {scale}");
                    }
    }

    [Fact]
    public void Each_drive_takes_the_ships_that_go_through_its_widest_wormhole()
    {
        Assert.Equal([66, 166, 400, 100, 250, 600], new[] { DriveSize.Performance, DriveSize.Industrial, DriveSize.Military, DriveSize.PrototechPerformance, DriveSize.PrototechIndustrial, DriveSize.PrototechMilitary }
            .Select(d => Math.Floor(World.For(d).WidestShip + 1e-9)));
        Assert.True(Industrial.LetsThrough(166) && !Industrial.LetsThrough(167));
    }

    [Fact]
    public void Where_pilots_cannot_choose_it_is_always_the_servers_scale() =>
        Assert.Equal((60, 60), ((Industrial with { MouthScale = 3, MaxMouthScale = 3 }).MouthFor(20, 5), (Industrial with { MouthScale = 3, MaxMouthScale = 1 }).MouthFor(20, 5)));

    /// <summary>A drive at its limit opens one tighter than usual for a large ship, but not for less power: the drives made for such ships haul them for less.</summary>
    [Fact]
    public void A_tight_fit_is_no_bargain()
    {
        double At(DriveSize size, double km, double ship) => World.For(size) is var rules ? JumpQuote.For(rules, km, rules.MouthFor(ship), 0, ship).TotalKwh : 0;
        PowerPrice price = new(Industrial);
        Assert.Equal(price.ToOpen(1000, 400) + price.ToHold(1000, 400, 20), At(DriveSize.Industrial, 1000, 160), 6);
        Assert.Equal(JumpQuote.For(Industrial, 1000, 200, 0).TotalKwh, At(DriveSize.Industrial, 1000, 80), 6);                              // (one with room costs what it is wide)
        Assert.Equal(JumpQuote.For(Industrial, 1000, 250, 0).Hydrogen, JumpQuote.For(Industrial, 1000, 250, 0, 160).Hydrogen, 6);         // (and coolant goes by the wormhole itself)
        // The widest ship a drive takes jumps less far from its store alone, or leans on batteries.
        Assert.True(At(DriveSize.Military, 2000, 400) > new PowerPrice(World.For(DriveSize.Military)).Store());
        foreach ((DriveSize size, double ship) in new[] { (DriveSize.Performance, 66.0), (DriveSize.Industrial, 166), (DriveSize.Military, 400), (DriveSize.PrototechPerformance, 100), (DriveSize.PrototechIndustrial, 250), (DriveSize.PrototechMilitary, 600) })
            Assert.True(At(size, 0.7 * World.For(size).Drive.MaxKm, ship) < new PowerPrice(World.For(size)).Store(), $"{size}");
    }

    [Fact]
    public void A_wider_one_costs_more_power()
    {
        double At(double scale) => JumpQuote.For(Industrial, 1000, Industrial.MouthFor(40, scale), 0).TotalKwh;
        Assert.True(At(2.5) < At(3.5) && At(3.5) < At(5));
    }
}
