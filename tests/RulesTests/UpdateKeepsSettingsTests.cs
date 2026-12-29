using System.Text.Json;
using System.Text.Json.Nodes;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>An update adds the settings that are new to a file, and changes none that are in it.</summary>
public class UpdateKeepsSettingsTests
{
    private static readonly JsonDocumentOptions Comments = new() { CommentHandling = JsonCommentHandling.Skip };
    private static JsonObject Object(string json) => JsonNode.Parse(json, null, Comments)!.AsObject();

    /// <summary>What a server had in its file on 0.7.25, before the balance was gone over: every one of these defaults is another now, or could be.</summary>
    private const string From0725 = """
        { "FileVersion": 12, "Debug": false, "Benchmark": true, "ShipMaxKm": 1000, "SecondsPer1000Km": 10, "MinTripSeconds": 5, "MinExitSpeed": 10, "PullSpeed": 50,
          "MetresAhead": 50, "MouthScale": 2, "DarkTimeFactor": 4, "PassThroughBystanders": true, "StationGateFromCentreMetres": 1000, "SmallMaxKm": 650, "SmallHeatFactor": 1.5,
          "Cooling": "ice", "StationCooling": false, "HeatBase": 200, "IcePerDegree": 5, "StationHoldHeatPerMW": 0.02, "OpenSizeExponent": 0.5, "GateOpenCostFactor": 0.5,
          "GateHoldBaseMW": 5, "GateHoldMWPer1000Km": 7.5,
          "Recipes": {
            "Small": { "Needed": { "Ultra-Resistant Plate": 10, "Gravity Core": 2, "Mainframe": 2, "Ion Accelerator": 1, "Advanced Compressor": 1, "Laser": 2, "Superconductor": 4 }, "Finishing": { "Ultra-Resistant Plate": 6 } },
            "Large": { "Needed": { "Steel Plate": 4 }, "Finishing": {} },
            "Station": { "Needed": { "Ultra-Resistant Plate": 50, "Gravity Core": 12 }, "Finishing": { "Ultra-Resistant Plate": 30 } } } }
        """;

    /// <summary>The gates between NPC stations stand as the mod comes. A file that has them off keeps them off.</summary>
    [Theory]
    [InlineData("{}", true)]
    [InlineData("""{ "FileVersion": 19, "StationGateNetwork": false }""", false)]
    [InlineData("""{ "FileVersion": 19, "StationGateNetwork": true }""", true)]
    public void Gates_between_NPC_stations_stand_unless_the_file_says_not(string file, bool stand) =>
        Assert.Equal(stand, WormholeConfig.Parse(WormholeConfig.Parse(file).ToJson()).StationGateNetwork);

    [Fact]
    public void Nothing_in_an_older_file_is_changed_whichever_version_wrote_it()
    {
        int newest = new WormholeConfig().FileVersion;
        for (int version = 0; version < newest; version++)
        {
            JsonObject before = Object(From0725);
            if (version == 0)
                before.Remove("FileVersion"); // (the first ones had none)
            else
                before["FileVersion"] = version;
            JsonObject after = Object(WormholeConfig.Parse(before.ToJsonString(), out bool updated).ToJson());
            Assert.True(updated);
            foreach ((string name, JsonNode? value) in before)
                if (name == "Recipes") // (drives that came later are added there)
                    foreach ((string drive, JsonNode? cost) in value!.AsObject())
                        Assert.True(JsonNode.DeepEquals(cost, after[name]![drive]), $"version {version}, {drive}: {cost?.ToJsonString()} became {after[name]![drive]?.ToJsonString()}");
                else if (name != "FileVersion" && !MovedSettings.Gone.Contains(name)) // (those: MovedSettingsTests)
                    Assert.True(JsonNode.DeepEquals(value, after[name]), $"version {version}, {name}: {value?.ToJsonString()} became {after[name]?.ToJsonString()}");
            Assert.Equal(newest, (int)after["FileVersion"]!);
        }
    }

    /// <summary>Each setting by itself, at something that isn't its default: that too comes through as it was.</summary>
    [Fact]
    public void Every_setting_that_was_changed_by_hand_is_kept()
    {
        JsonObject defaults = Object(JsonSerializer.Serialize(new WormholeConfig()));
        foreach ((string name, JsonNode? value) in defaults)
        {
            JsonNode? own = value?.GetValueKind() switch
            {
                JsonValueKind.True => false,
                JsonValueKind.False => true,
                JsonValueKind.Number when name != "FileVersion" => (double)value! is var number && number >= 2 ? number - 0.5 : number + 0.25,
                _ => null,
            };
            if (own == null)
                continue;
            var file = new JsonObject { ["FileVersion"] = 9, [name] = own };
            JsonObject after = Object(WormholeConfig.Parse(file.ToJsonString()).ToJson());
            Assert.True(after[name]!.ToJsonString() == file[name]!.ToJsonString(), $"{name}: {file[name]!.ToJsonString()} became {after[name]!.ToJsonString()}");
        }
    }

    [Fact]
    public void The_players_own_file_gets_what_is_new_and_keeps_the_rest()
    {
        const string old = """{ "Brightness": 1.5, "Colour": [0.35, 0.68, 1], "Volume": 0.25, "Comments": true, }""";
        Assert.True(NewSettings.MissingFrom(old, SettingNotes.Effects));
        var format = new JsonSerializerOptions { WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        string written = JsonSerializer.Deserialize<EffectSettings>(old, format)!.ToJson(format);
        Assert.False(NewSettings.MissingFrom(written, SettingNotes.Effects)); // and so it is written once only
        JsonObject after = Object(written);
        Assert.Equal((1.5, 0.25, 0.35, 0.9), ((double)after["Brightness"]!, (double)after["Volume"]!, (double)after["Colour"]![0]!, (double)after["ExitFade"]!));
    }

    [Fact]
    public void Comments_of_an_older_version_are_written_anew_once_and_the_values_stay()
    {
        var format = new JsonSerializerOptions { WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        string now = new EffectSettings { TunnelWeb = 5, Dust = 0.5f }.ToJson(format);
        string old = now.Replace("How bright and blue the tunnel is", "How bright the Citizen tunnel is", StringComparison.Ordinal);
        Assert.NotEqual(now, old);
        Assert.True(NewSettings.OldNotesIn(old, now));
        string after = JsonSerializer.Deserialize<EffectSettings>(old, format)!.ToJson(format);
        Assert.Equal(now, after); // (5 and 0.5 as they had them)
        Assert.False(NewSettings.OldNotesIn(after, now));
        Assert.False(NewSettings.OldNotesIn(after.Replace("\n", "\r\n", StringComparison.Ordinal), now));
        string bare = string.Join('\n', old.Split('\n').Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
        Assert.False(NewSettings.OldNotesIn(bare, now)); // whoever took them out keeps it so
    }

    [Fact]
    public void What_is_new_is_added_and_a_second_start_changes_nothing()
    {
        string once = WormholeConfig.Parse(From0725).ToJson();
        JsonObject after = Object(once);
        foreach ((string name, JsonNode? _) in Object(JsonSerializer.Serialize(new WormholeConfig())))
            Assert.True(after.ContainsKey(name), name);
        Assert.Equal(once, WormholeConfig.Parse(once, out bool again).ToJson());
        Assert.False(again);
    }
    /// <summary>Audit, 21 Dec: an update wrote values back as the mod holds them in range, not as the admin typed them.</summary>
    [Fact]
    public void Values_the_mod_holds_in_range_are_still_written_as_typed()
    {
        const string file = """{ "FileVersion": 18, "CruiseSpeed": 250, "StationMaxKm": 500000, "Cooling": "water", "DarkDamageLeast": 0.7, "DarkDamageMost": 0.2 }""";
        WormholeConfig asWritten = WormholeConfig.AsWritten(file, out bool updated, out _);
        Assert.True(updated);
        JsonObject after = Object(asWritten.ToJson());
        Assert.Equal((250.0, 500000.0, "water", 0.7, 0.2), ((double)after["CruiseSpeed"]!, (double)after["StationMaxKm"]!, (string)after["Cooling"]!, (double)after["DarkDamageLeast"]!, (double)after["DarkDamageMost"]!));
        Assert.Equal(new WormholeConfig().FileVersion, (int)after["FileVersion"]!);
        WormholeConfig inUse = asWritten.Sane(); // (in use they are held in range)
        Assert.True(inUse.DarkDamageLeast <= inUse.DarkDamageMost);
    }

    [Fact]
    public void A_setting_the_mod_does_not_know_is_kept_in_the_file()
    {
        const string file = """{ "FileVersion": 18, "ShipMaxKms": 9000, "CruiseSpeed": 80 }""";
        WormholeConfig asWritten = WormholeConfig.AsWritten(file, out _, out _);
        string again = SettingsText.Keep(file, asWritten.ToJson(), SettingsText.Names(new WormholeConfig(), WormholeConfig.FileFormat));
        JsonObject after = Object(again);
        Assert.Equal(9000.0, (double)after["ShipMaxKms"]!);
        Assert.Equal(80.0, (double)after["CruiseSpeed"]!);
    }

    [Fact]
    public void A_file_missing_a_setting_is_written_again_whatever_its_version_says()
    {
        JsonObject full = Object(new WormholeConfig().ToJson());
        WormholeConfig.AsWritten(full.ToJsonString(), out bool whole, out _);
        Assert.False(whole);
        full.Remove("ShipsSway");
        WormholeConfig.AsWritten(full.ToJsonString(), out bool missing, out _);
        Assert.True(missing);
    }

    /// <summary>Until 0.8.20 DarkDamage was how much a trip costs: a server that set its own keeps it as both ends of the new range.</summary>
    [Theory]
    [InlineData(0.2, 0.2, 0.2)]
    [InlineData(0.9, 0.9, 0.9)]
    [InlineData(0.5, 0.1, 0.6)] // (left at the old default: the new range)
    public void A_dark_damage_set_before_the_range_keeps_what_it_meant(double old, double least, double most)
    {
        WormholeConfig rules = WormholeConfig.Parse($$"""{ "FileVersion": 18, "DarkDamage": {{old.ToString(System.Globalization.CultureInfo.InvariantCulture)}} }""");
        Assert.Equal((least, most), (rules.DarkDamageLeast, rules.DarkDamageMost));
    }

    [Fact]
    public void A_switch_in_the_game_changes_only_that_setting_in_the_file()
    {
        WormholeConfig asWritten = WormholeConfig.AsWritten("""{ "FileVersion": 19, "CruiseSpeed": 250, "Debug": false }""", out _, out _);
        WormholeConfig inUse = asWritten.Sane();
        WormholeConfig switched = inUse with { Debug = true };
        WormholeConfig written = SettingsText.Apply(asWritten, inUse, switched, WormholeConfig.FileFormat);
        Assert.Equal((250.0, true), (written.CruiseSpeed, written.Debug));
    }
    [Fact]
    public void A_setting_written_twice_does_not_stop_the_update()
    {
        const string file = """{ "FileVersion": 18, "CruiseSpeed": 80, "CruiseSpeed": 90, "Zed": 1, "Zed": 5 }""";
        WormholeConfig asWritten = WormholeConfig.AsWritten(file, out _, out _);
        JsonObject after = Object(SettingsText.Keep(file, asWritten.ToJson(), SettingsText.Names(new WormholeConfig(), WormholeConfig.FileFormat)));
        Assert.Equal((90.0, 5.0), ((double)after["CruiseSpeed"]!, (double)after["Zed"]!));
    }
}
