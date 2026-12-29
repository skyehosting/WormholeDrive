using System.Text.Json;
using System.Text.Json.Nodes;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Each drive has settings of its own now: what a server had set for its drives goes to where it stands now, and nothing else in its file changes.</summary>
public class MovedSettingsTests
{
    /// <summary>The settings file as each version wrote it, wherever one was unlike the one before (made with the rules of that version).</summary>
    private static readonly JsonObject Released = Object(File.ReadAllText(Path.Combine(
        AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar + "tests" + Path.DirectorySeparatorChar)[0], "tests", "RulesTests", "Released", "configs.json")));

    public static TheoryData<string> Versions => new(Released.Select(p => p.Key));

    private static JsonObject Object(string json) => JsonNode.Parse(json, null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })!.AsObject();

    /// <summary>As the game starts with a file: what is written back, and whether it is.</summary>
    private static string Started(string file, out bool written)
    {
        string carried = MovedSettings.Carry(file, out _);
        WormholeConfig rules = WormholeConfig.AsWritten(carried, out bool updated, out IReadOnlyList<string> wrong);
        Assert.Empty(wrong);
        written = updated || carried != file;
        return SettingsText.Keep(carried, rules.ToJson(), SettingsText.Names(new WormholeConfig(), WormholeConfig.FileFormat));
    }

    private static void StaysAsItIs(string file)
    {
        string again = Started(file, out bool written);
        Assert.False(written, "a second start wrote the file again");
        Assert.Equal(file, again);
        Assert.Equal(file, MovedSettings.Carry(file, out string told));
        Assert.Empty(told);
    }

    private static void TheRestIsAsItWas(JsonObject before, JsonObject after)
    {
        foreach ((string name, JsonNode? value) in before)
            if (MovedSettings.Gone.Contains(name))
                Assert.False(after.ContainsKey(name), $"{name} is still there");
            else if (name == "Recipes") // (drives that came later are added there)
                Assert.All(value!.AsObject(), cost => Assert.True(JsonNode.DeepEquals(cost.Value, after[name]![cost.Key]), cost.Key));
            else if (name != "FileVersion")
                Assert.True(JsonNode.DeepEquals(value, after[name]), $"{name}: {value?.ToJsonString()} became {after[name]?.ToJsonString()}");
    }

    [Theory, MemberData(nameof(Versions))]
    public void A_file_nobody_touched_gets_the_new_drives_numbers(string version)
    {
        string old = Released[version]!.ToJsonString(), now = Started(old, out bool written);
        Assert.True(written);
        JsonObject after = Object(now), made = Object(new WormholeConfig().ToJson());
        TheRestIsAsItWas(Object(old), after);
        foreach (string name in made.Select(p => p.Key).Where(n => n is "TravelTime" or "GateSecondsPer1000Km" or "StationCoolingPerSecond" || n.EndsWith("Drive")))
            Assert.True(JsonNode.DeepEquals(made[name], after[name]), $"{name}: {after[name]?.ToJsonString()}");
        StaysAsItIs(now);
    }

    [Theory, MemberData(nameof(Versions))]
    public void Every_number_somebody_had_set_goes_where_it_stands_now(string version)
    {
        JsonObject old = Object(Released[version]!.ToJsonString());
        foreach ((string name, JsonNode? value) in old.ToList())
            old[name] = value?.GetValueKind() switch
            {
                JsonValueKind.True => false,
                JsonValueKind.False => true,
                JsonValueKind.Number when name != "FileVersion" => (double)value! + 0.75,
                _ => value?.DeepClone(),
            };
        string now = Started(old.ToJsonString(), out _);
        JsonObject after = Object(now);
        TheRestIsAsItWas(old, after);
        double Was(string name) => (double)old[name]!;
        double Is(string drive, string name) => (double)after[drive]![name]!;
        Assert.Equal((Was("ShipMaxKm"), Was("ChargeMW"), Was("CapacitorMWh"), Was("CoolingPerSecond")),
            (Is("MilitaryDrive", "MaxKm"), Is("MilitaryDrive", "ChargeMW"), Is("MilitaryDrive", "CapacitorMWh"), Is("MilitaryDrive", "CoolingPerSecond")));
        Assert.Equal((Was("SmallMaxKm"), Math.Round(Was("SmallMaxShipMetres") * Was("MouthScale"), 2), Was("SmallChargeMW"), Was("SmallCapacitorMWh"), Was("SmallPowerFactor"), Was("SmallHeatFactor"), Was("CoolingPerSecond")),
            (Is("PerformanceDrive", "MaxKm"), Is("PerformanceDrive", "MaxWormholeMetres"), Is("PerformanceDrive", "ChargeMW"), Is("PerformanceDrive", "CapacitorMWh"),
                Is("PerformanceDrive", "PowerFactor"), Is("PerformanceDrive", "HeatFactor"), Is("PerformanceDrive", "CoolingPerSecond")));
        Assert.Equal(Was("CoolingPerSecond"), (double)after["StationCoolingPerSecond"]!);
        Assert.Equal((48, 600), (Is("MilitaryDrive", "SecondsPer1000Km"), Is("MilitaryDrive", "MaxWormholeMetres"))); // (nobody could set those: as they come)
        StaysAsItIs(now);
    }

    [Theory]
    [InlineData(120), InlineData(33), InlineData(1.5), InlineData(35)]
    public void A_servers_own_travel_time_stays_for_its_gates_and_the_drives_lie_round_it(double seconds)
    {
        WormholeConfig rules = WormholeConfig.Parse($$"""{ "FileVersion": 24, "SecondsPer1000Km": {{seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, "MinTripSeconds": 1 }""");
        double Trip(DriveSize size) => rules.For(size).TripSeconds(2000);
        Assert.Equal(2 * seconds, Trip(DriveSize.Station), 3);
        Assert.Equal(2 * seconds, Trip(DriveSize.Industrial), 3);
        Assert.Equal(2 * seconds * 48 / 35, Trip(DriveSize.Military), 3);
    }

    [Fact]
    public void What_somebody_set_in_the_new_place_stays()
    {
        const string both = """{ "FileVersion": 26, "MilitaryDrive": { "MaxKm": 900, "ChargeMW": 24 }, "ShipMaxKm": 1500, "chargemw": 25, "TravelTime": 3, "SecondsPer1000Km": 44 }""";
        WormholeConfig rules = WormholeConfig.Parse(both);
        Assert.Equal((900, 25), (rules.MilitaryDrive.MaxKm, rules.MilitaryDrive.ChargeMW)); // (24 is what it comes with: nobody has set that)
        Assert.Equal((3, 35), (rules.TravelTime, rules.GateSecondsPer1000Km));
        Assert.Equal(22, rules.MilitaryDrive.CapacitorMWh);
    }

    [Fact]
    public void The_log_says_in_one_line_what_went_where()
    {
        MovedSettings.Carry("""{ "FileVersion": 24, "SmallMaxKm": 650, "ShipMaxKm": 2000, "SecondsPer1000Km": 120, "ChargeMW": "lots" }""", out string told);
        Assert.Equal("Each drive has its own settings now. Carried over: ChargeMW was no number and is left out, SmallMaxKm 650 is PerformanceDrive.MaxKm 650 now. "
            + "Trips here take 3.43 times as long as the drives are made for (TravelTime), because this file had 120 s for each 1,000 km. Gates take as long as before (GateSecondsPer1000Km). "
            + "Set TravelTime to 1 for the drives' own speeds. The new drives have their own numbers: look at IndustrialDrive and the three Prototech sections.", told);
        MovedSettings.Carry("""{ "FileVersion": 24, "SecondsPer1000Km": 12 }""", out told); // (what the quick trips of 0.9.9 left behind)
        Assert.Equal("Each drive has its own settings now. Trips here take 0.34 times as long as the drives are made for (TravelTime), because this file had 12 s for each 1,000 km. "
            + "Gates take as long as before (GateSecondsPer1000Km). Set TravelTime to 1 for the drives' own speeds.", told);
        MovedSettings.Carry("""{ "FileVersion": 24, "SecondsPer1000Km": 35 }""", out told);
        Assert.Equal("Each drive has its own settings now. Gates take as long as before (GateSecondsPer1000Km).", told);
        MovedSettings.Carry("""{ "FileVersion": 24, "SecondsPer1000Km": 44, "TravelTime": 3 }""", out told);
        Assert.Equal("Each drive has its own settings now. GateSecondsPer1000Km is 35 now, before TravelTime.", told);
        MovedSettings.Carry("""{ "FileVersion": 24, "ShipMaxKm": 2000 }""", out told);
        Assert.Contains("None of the old ones had been changed", told);
    }

    /// <summary>How wide an opening may be was all that held a large drive back: a server that let wider ships through than the Military takes goes on doing so.</summary>
    [Theory]
    [InlineData(2500, 2.5, 2500, 1000), InlineData(1000, 1.5, 1000, 666.6), InlineData(9000, 1, 5000, 4545), InlineData(1000, 2, 1000, 500)]
    [InlineData(1000, 2.5, 600, 400), InlineData(800, 2.5, 600, 320), InlineData(1000, 4, 600, 250)]
    public void Ships_as_wide_as_a_server_allowed_still_pass(double mouth, double scale, double widest, double ship)
    {
        string N(double v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);
        bool wider = widest > 600;
        foreach (string more in new[] { ", \"ShipMaxKm\": 2000", "" }) // (with an old setting in the file, and with none)
        {
            string old = $$"""{ "FileVersion": 24, "MaxMouthMetres": {{N(mouth)}}, "MouthScale": {{N(scale)}}{{more}} }""", now = Started(old, out _);
            MovedSettings.Carry(old, out string told);
            WormholeConfig rules = WormholeConfig.Parse(now);
            Assert.Equal(widest, rules.MilitaryDrive.MaxWormholeMetres);
            Assert.True(rules.For(DriveSize.Military).LetsThrough(ship) && rules.For(DriveSize.Large).LetsThrough(ship));
            Assert.Equal(new IndustrialRules().MaxWormholeMetres, rules.IndustrialDrive.MaxWormholeMetres);
            Assert.Equal(wider, told.Contains($"MilitaryDrive.MaxWormholeMetres is {N(widest)} now"));
            Assert.Equal(wider, told.Contains("look at IndustrialDrive"));
            StaysAsItIs(now);
        }
        // A file of today that says so means it, and what somebody has set for the drive itself stays.
        Assert.Equal(600, WormholeConfig.Parse($$"""{ "FileVersion": 27, "MaxMouthMetres": {{N(mouth)}}, "MouthScale": {{N(scale)}} }""").MilitaryDrive.MaxWormholeMetres);
        Assert.Equal(300, WormholeConfig.Parse($$"""{ "FileVersion": 24, "MaxMouthMetres": {{N(mouth)}}, "MouthScale": {{N(scale)}}, "MilitaryDrive": { "MaxWormholeMetres": 300 } }""").MilitaryDrive.MaxWormholeMetres);
    }

    /// <summary>Second audit, 24 Dec: a list the mod doesn't know, written with a comment and a comma too many, kept everything from being carried over.</summary>
    [Fact]
    public void A_list_with_a_comment_in_it_is_no_trouble()
    {
        const string file = "{ \"FileVersion\": 24, \"Mine\": [ 1, /* two */ 2, ], \"SmallMaxKm\": 300 }";
        JsonObject after = Object(Started(file, out _));
        Assert.Equal((300, 2), ((double)after["PerformanceDrive"]!["MaxKm"]!, after["Mine"]!.AsArray().Count));
        Assert.False(after.ContainsKey("SmallMaxKm"));
    }

    [Fact]
    public void A_file_that_cant_be_read_is_left_for_whoever_reads_it_to_complain()
    {
        foreach (string broken in new[] { "", "[]", "{ \"ShipMaxKm\": 5", "{ \"Debug\": true\n \"ShipMaxKm\": 5 }" })
        {
            Assert.Same(broken, MovedSettings.Carry(broken, out string told));
            Assert.Empty(told);
        }
    }

    [Fact]
    public void Comments_misspelt_names_and_one_written_twice_are_no_trouble()
    {
        const string file = "{ // mine\n \"FileVersion\": 24, \"SmallMaxKm\": 300, \"SmallMaxKm\": 400, \"ShipMaxKms\": 9000, \"SmallPowerFactor\": 0.6, }";
        JsonObject after = Object(Started(file, out _));
        Assert.Equal((400, 9000, 0.4), ((double)after["PerformanceDrive"]!["MaxKm"]!, (double)after["ShipMaxKms"]!, (double)after["PerformanceDrive"]!["PowerFactor"]!));
        Assert.False(after.ContainsKey("SmallMaxKm"));
    }
}
