using System.Text.Json;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class SettingNotesTests
{
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    [Fact]
    public void Every_setting_is_explained_once_and_nothing_is_that_isnt_there()
    {
        void Same(Type settings, IReadOnlyList<SettingGroup> groups)
        {
            var there = settings.GetProperties().Where(p => p.CanWrite && !p.IsDefined(typeof(System.Text.Json.Serialization.JsonIgnoreAttribute), false)).Select(p => p.Name).Order().ToList();
            Assert.Equal(there, groups.SelectMany(g => g.Notes).Select(n => n.Name).Order().ToList());
            Assert.All(groups.SelectMany(g => g.Notes), n => Assert.InRange(n.Text.Length, 20, 200));
        }
        Same(typeof(WormholeConfig), SettingNotes.Config);
        Same(typeof(EffectSettings), SettingNotes.Effects);
    }

    [Fact]
    public void The_file_explains_itself_and_still_reads_the_same()
    {
        var own = new WormholeConfig { ShipMinKm = 12.5, IndustrialDrive = new() { MaxKm = 1234.5 }, EscortShip = "Somebody's \"ship\" // not a comment, really", Cooling = "ice", Debug = true };
        string text = own.ToJson();
        Assert.Equal(own, WormholeConfig.Parse(text, out bool updated));
        Assert.False(updated);
        string[] lines = text.Replace("\r", "").Split('\n');
        foreach (string name in SettingNotes.Config.SelectMany(g => g.Notes).Select(n => n.Name))
        {
            int at = Array.FindIndex(lines, l => l.StartsWith($"  \"{name}\":"));
            Assert.True(at > 1, name);
            Assert.StartsWith("  // ", lines[at - 1]);                       // what it does stands above it
            int before = at - 1;
            while (lines[before].StartsWith("  // "))
                before--;
            Assert.Equal("", lines[before]);                                // and a blank line above that
        }
        Assert.All(lines.Where(l => l.TrimStart().StartsWith("//")), l => Assert.True(l.Length <= 125, l));
        string bare = (own with { Comments = false }).ToJson();
        Assert.DoesNotContain("// ", bare.Replace("// not a comment", ""));
        Assert.Equal(own with { Comments = false }, WormholeConfig.Parse(bare));
    }

    [Fact]
    public void The_players_file_does_too()
    {
        string text = new EffectSettings { Volume = 0.5f }.ToJson(Format);
        EffectSettings read = LenientJson.Read<EffectSettings>(text, Format, out IReadOnlyList<string> wrong);
        Assert.Empty(wrong);
        Assert.Equal((0.5f, 28), (read.Volume, read.Steps));
        Assert.Equal(new EffectSettings().Colour, read.Colour);
        Assert.Contains("\"Colour\": [ 0.316, 0.648, 1 ]", text);
    }

    /// <summary>The site's wiki is made from the same words (tools/wiki, run by tools/package.sh): it must not be behind.</summary>
    [Fact]
    public void The_wiki_has_every_setting_as_it_is_now()
    {
        string root = AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar + "tests" + Path.DirectorySeparatorChar)[0];
        string wiki = File.ReadAllText(Path.Combine(root, "docs", "wiki.html"));
        Assert.DoesNotContain("{{", wiki);
        string version = File.ReadAllText(Path.Combine(root, "WormholeDrive.csproj")).Split("<Version>")[1].Split('<')[0];
        Assert.Contains($"For version {version}<", wiki); // the one that is being released
        JsonElement config = JsonSerializer.SerializeToElement(new WormholeConfig()), effects = JsonSerializer.SerializeToElement(new EffectSettings());
        foreach ((IReadOnlyList<SettingGroup> groups, JsonElement defaults) in new[] { (SettingNotes.Config, config), (SettingNotes.Effects, effects) })
            foreach (SettingNote note in groups.SelectMany(g => g.Notes))
            {
                string entry = $"<dt>{note.Name}<span>";
                if (defaults.GetProperty(note.Name) is { ValueKind: not (JsonValueKind.Object or JsonValueKind.Array) } value)
                    entry += $"{System.Net.WebUtility.HtmlEncode(value.GetRawText())}</span></dt><dd>{System.Net.WebUtility.HtmlEncode(note.Text)}</dd>";
                Assert.True(wiki.Contains(entry), $"{note.Name}: run dotnet run -c Release --project tools/wiki");
            }
    }

    /// <summary>A file from before has no explanations: it gets them, and keeps what was set in it.</summary>
    [Fact]
    public void An_older_file_gets_the_explanations_and_keeps_its_values()
    {
        WormholeConfig old = WormholeConfig.Parse("""{ "FileVersion": 15, "StationMaxKm": 900, "StationCooling": false }""", out bool updated);
        Assert.True(updated);
        Assert.Equal((900, false, true), (old.StationMaxKm, old.StationCooling, old.Comments));
        Assert.Matches("// Greatest distance between two linked stations, in km\\.[^\\n]*\\n(  //[^\\n]*\\n)*  \"StationMaxKm\": 900,", old.ToJson());
    }
}
