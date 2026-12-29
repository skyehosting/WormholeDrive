using WormholeDrive.Rules;
using Xunit;

/// <summary>What a player reads in the log when the game has no Harmony for us: whose it is, where it lies, and what to do about it.</summary>
public class HarmonyClashTests
{
    private const string Ours = @"C:\SE2Plugins\WormholeDrive\0Harmony.dll", Theirs = @"C:\Plugins\se2online\0Harmony.dll";

    private static HarmonyClash Clash(string? has, string? from = Theirs, string? by = "Y51_SE2Online", bool ours = true) =>
        new(new Version(2, 3, 6, 0), has == null ? null : new Version(has), from, by, Ours, ours, "It doesn't match.");

    [Fact]
    public void An_older_one_is_named_with_the_plugin_that_brought_it()
    {
        string says = Clash("2.3.3.0").Says();
        Assert.StartsWith("There are no wormholes in this game: Y51_SE2Online was loaded before WormholeDrive", says);
        Assert.Contains($"Harmony 2.3.3 ({Theirs})", says);
        Assert.Contains("needs 2.3.6 or newer", says);
        Assert.Contains("Put WormholeDrive above it in the plugin list, or update it.", says);
    }

    [Fact]
    public void One_whose_plugin_is_not_known_is_told_of_all_the_same()
    {
        string says = Clash("2.3.3.0", from: null, by: null).Says();
        Assert.Contains("another plugin was loaded before WormholeDrive and brought Harmony 2.3.3.", says);
        Assert.Contains("Put WormholeDrive above the others", says);
    }

    [Fact]
    public void Without_any_the_player_is_sent_to_the_whole_folder()
    {
        string says = Clash(null, null, null, ours: false).Says();
        Assert.Contains($"{Ours} is missing. Unpack the whole WormholeDrive folder anew.", says);
        Assert.DoesNotContain("plugin list", says);
    }

    /// <summary>Another plugin's, new enough, and it lacks something we use: what .NET said goes along, and it is again the order that helps.</summary>
    [Theory]
    [InlineData("2.3.6.0"), InlineData("2.10.0.0"), InlineData("3.0")]
    public void One_that_is_new_enough_and_still_no_good_is_told_of_with_its_plugin(string has)
    {
        string says = Clash(has).Says();
        Assert.Contains("Y51_SE2Online was loaded before WormholeDrive and brought Harmony", says);
        Assert.Contains("WormholeDrive can't use that one (It doesn't match.).", says);
        Assert.Contains("Put WormholeDrive above it in the plugin list, or update it.", says);
    }

    /// <summary>Ours itself, or nobody knows whose: then it is something else, and what .NET said goes along.</summary>
    [Theory]
    [InlineData("2.4.3.0", Ours), InlineData("2.4.3.0", @"c:\se2plugins\wormholedrive\0harmony.DLL"), InlineData("2.4.3.0", null), InlineData(null, null)]
    public void Anything_else_is_told_as_it_came(string? has, string? from) => Assert.Contains("can't be used (It doesn't match.)", Clash(has, from, by: null).Says());

    [Theory]
    [InlineData("2.3", "2.3"), InlineData("2.3.3", "2.3.3"), InlineData("1.2.0.1", "1.2.0")]
    public void A_version_reads_as_it_is_known(string has, string read) => Assert.Contains($"brought Harmony {read} (", Clash(has).Says());

    /// <summary>On a server everybody who opens a panel reads this one: no folder of its owner's in it.</summary>
    [Fact]
    public void The_panel_names_no_folder()
    {
        Assert.DoesNotContain('\\', HarmonyClash.InPanel);
        Assert.StartsWith("There are no wormholes in this game", HarmonyClash.InPanel);
    }
}
