using System.Diagnostics;
using System.Globalization;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What is written into worlds here is read by every later version, and kept as it is by 0.8.32: the texts themselves may not change.</summary>
public class SavedNameTests
{
    private const string Id = "3f2a51c07b9d4e16a0c8e5d24b71f903";

    [Theory]
    [InlineData(true, 0f, Id)]
    [InlineData(false, 0f, Id + ";failsafe=off")]
    [InlineData(true, 3.5f, Id + ";size=3.5")]
    [InlineData(false, 3.5f, Id + ";failsafe=off;size=3.5")]
    [InlineData(false, 2.7182817f, Id + ";failsafe=off;size=2.7182817")]
    public void The_settings_stand_behind_the_name_and_come_back(bool failsafe, float size, string saved)
    {
        var name = new SavedName(Id, failsafe, size);
        Assert.Equal(saved, name.Write());
        Assert.Equal(name, SavedName.Read(saved));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Without_a_name_there_is_none(string? saved) => Assert.Equal(new SavedName(""), SavedName.Read(saved));

    [Theory]
    [InlineData(";later=7;failsafe=off;what is this;;size=4;=;", false, 4f)]
    [InlineData(";size=4;failsafe=off", false, 4f)]   // in any order
    [InlineData(";size=3;size=4", true, 4f)]          // the last one holds
    [InlineData(";failsafe=on;FAILSAFE=OFF; failsafe=off;failsafe=offside", true, 0f)]
    [InlineData(";sizes=4;size;resize=4", true, 0f)]
    public void Pieces_that_it_does_not_know_are_passed_over(string behind, bool failsafe, float size) =>
        Assert.Equal(new SavedName(Id, failsafe, size), SavedName.Read(Id + behind));

    [Theory]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("-Infinity")]
    [InlineData("1e99")]
    [InlineData("-3.5")]
    [InlineData("0")]
    [InlineData("")]
    [InlineData("3,5")]
    [InlineData("1,000")]
    [InlineData("wide")]
    [InlineData("0x10")]
    public void A_size_that_is_none_is_as_if_none_were_set(string size) => Assert.Equal(new SavedName(Id, Failsafe: false), SavedName.Read($"{Id};size={size};failsafe=off"));

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-1f)]
    [InlineData(0f)]
    public void Nor_is_one_written(float size) => Assert.Equal(Id, new SavedName(Id, true, size).Write());

    [Theory]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ar-SA")]
    public void It_is_the_same_text_where_numbers_are_written_with_a_comma(string where)
    {
        CultureInfo was = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(where);
            Assert.Equal(Id + ";size=3.5", new SavedName(Id, true, 3.5f).Write());
            Assert.Equal(3.5f, SavedName.Read(Id + ";size=3.5").WormholeScale);
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }

    /// <summary>A name can be anything that somebody has written into a blueprint: it is read without an error, at once, and doesn't grow from save to save.</summary>
    [Fact]
    public void Whatever_somebody_wrote_there_is_read_and_done_with()
    {
        string[] odd = [new string(';', 5_000_000), Id + ";size=" + new string('9', 5_000_000), new string('x', 5_000_000), Id + string.Concat(Enumerable.Repeat(";failsafe=off;size=5", 100_000)), "\0;\0;size=\0", "\ud800;size=\udfff", "{0};{Loc:x};<b>;size={0}", "size=3", "failsafe=off"];
        var watch = Stopwatch.StartNew();
        foreach (string text in odd)
        {
            SavedName read = SavedName.Read(text);
            Assert.Equal(text.Split(';')[0], read.Id);
            string again = read.Write();
            Assert.True(again.Length <= read.Id.Length + ";failsafe=off;size=".Length + 20);
            Assert.Equal(read, SavedName.Read(again));
        }
        Assert.True(watch.Elapsed.TotalSeconds < 5, $"{watch.Elapsed.TotalSeconds:0.0} s");
    }

    /// <summary>0.13.12 and 0.13.13 go by the whole name in a world that a later version has saved, and note places and trips under it.</summary>
    [Fact]
    public void Lists_that_were_kept_under_the_whole_name_belong_to_the_same_drive()
    {
        PlacesFile read = PlacesFile.Read($$"""
            { "Gates": { "1": { "Drive": "{{Id}}", "Name": "Home", "Code": "RT-41" }, "2": { "Drive": "other;size=3", "Name": "Far", "Code": "RT-42" }, "3": { "Drive": null } },
              "Drives": { "{{Id}}": { "Goal": "s:Old", "Gone": 900 }, "{{Id}};failsafe=off;size=3.5": { "Goal": "s:New", "Gone": 0 }, "third": { "Goal": "p:3" } } }
            """)!;
        Assert.Equal([Id, "other", ""], read.Gates.Values.Select(g => g.Drive));
        Assert.Equal([(Id, "s:New"), ("third", "p:3")], read.Drives.Select(d => (d.Key, d.Value.Goal!)));
    }
}
