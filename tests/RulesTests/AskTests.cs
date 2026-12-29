using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What a player's game may ask of the server, and how it is held to its bounds.</summary>
public class AskTests
{
    [Fact]
    public void A_request_arrives_as_it_was_sent()
    {
        Request sent = new("point") { Id = "p:41", Name = "Home" };
        Assert.Equal(sent, Request.Read(sent.ToJson()));
        Assert.Equal("""{"Do":"shutdown"}""", new Request("shutdown").ToJson());
        Assert.Equal(new Request("shutdown"), Request.Read(""" {"Do":" ShutDown ","Later":{"x":1}} """));  // from a newer game: what isn't known is passed over
    }

    [Theory]
    [InlineData(null), InlineData(""), InlineData("nonsense"), InlineData("[]"), InlineData("null"), InlineData("""{"Do":null}"""), InlineData("""{"Do":5}"""), InlineData("""{"Id":"x"}"""), InlineData("""{"Do":"\u0007"}""")]
    public void What_makes_no_sense_is_nothing(string? text) => Assert.Null(Request.Read(text));

    [Fact]
    public void A_name_is_one_short_line_of_text()
    {
        string Name(string name) => Request.Read(new Request("name") { Name = name }.ToJson())!.Name!;
        Assert.Equal("Home base", Name("  Ho\r\nme\u0000 base\u2028 "));
        Assert.Equal("evil", Name("\u202Eevil\u200B"));            // nothing that turns the rest of the line round
        Assert.Equal(40, Name(new string('x', 500)).Length);
        Assert.Equal("Łódź 基地", Name("Łódź 基地"));
        string rockets = Name(string.Concat(Enumerable.Repeat("🚀", 30)));  // never cut through the middle of a sign
        Assert.Equal(40, rockets.Length);
        Assert.False(char.IsHighSurrogate(rockets[^1]));
        Assert.Null(Request.Read(new Request("name") { Name = new string('x', 5000) }.ToJson()));
        Assert.Equal(100, Request.Read(new Request("goal") { Id = new string('i', 300) }.ToJson())!.Id!.Length);
    }

    [Fact]
    public void Ten_a_second_each_and_no_more()
    {
        var limit = new RequestLimit();
        for (int i = 0; i < 10; i++)
            Assert.True(limit.Allows(1, 5 + i * 0.05));
        Assert.False(limit.Allows(1, 5.9));
        Assert.True(limit.Allows(2, 5.9));          // somebody else's own ten
        Assert.True(limit.Allows(1, 6.01));
        for (int i = 0; i < 20; i++)
            limit.Allows(1, 100);
        Assert.True(limit.Allows(1, 0.5));          // another world, whose clock begins again
    }

    [Fact]
    public void An_older_game_is_told_once()
    {
        var games = new OlderGames();
        games.Greeted(1, 0);
        games.Greeted(2, 0);
        games.SaidHello(2, "0.14.0");
        games.Greeted(2, 1);                        // the answer to its second question: it says hello only once
        Assert.Empty(games.Due(29));
        Assert.Equal([(1L, null)], games.Due(31.5));
        Assert.Equal((true, false), (games.Silent(1), games.Silent(2)));
        games.Greeted(1, 32);                       // it asks again and again until it is answered
        Assert.Empty(games.Due(100));
        games.Forget(p => p == 2);
        games.Greeted(1, 200);                      // left and came back
        Assert.Equal([(1L, null)], games.Due(231));
        games.Greeted(3, 300);
        games.Forget(_ => false);
        Assert.Empty(games.Due(400));
    }

    /// <summary>Second audit, 24 Dec: a game fails at blocks it doesn't know, and nobody told its player why.</summary>
    [Fact]
    public void A_game_without_the_new_blocks_is_due_though_it_said_hello()
    {
        var games = new OlderGames();
        (int, string)[] hellos = [(1, "0.9.9"), (2, "0.14.0"), (3, "1.0.0-beta2"), (4, "?"), (5, "0.13.13")];
        foreach ((int player, string version) in hellos)
        {
            games.Greeted(player, 0);
            games.SaidHello(player, version);
        }
        Assert.Equal([(1L, "0.9.9"), (5L, "0.13.13")], games.Due(31)); // (the second has the blocks, but without their storage for ice)
        Assert.False(games.Silent(1));
        games.Forget(p => p != 1);
        games.Greeted(1, 100);                      // back with the new one
        games.SaidHello(1, "0.14.1");
        Assert.Empty(games.Due(200));
    }

    [Theory]
    [InlineData(null, true, false), InlineData("0.8.31", true, false), InlineData("0.9.9", true, false), InlineData("0.10.0", true, false), InlineData("0.11.0", false, false), InlineData("0.13.13", false, false)]
    [InlineData("0.14.0", false, true), InlineData("0.15.2", false, true), InlineData("?", false, true), InlineData("", false, true)]
    public void Versions_that_lack_blocks_or_the_storage_in_them(string? version, bool lacks, bool stores) =>
        Assert.Equal((lacks, stores), (VersionNotes.Lacks(version), VersionNotes.StoresIce(version)));

    [Fact]
    public void Both_sides_are_told_plainly()
    {
        Assert.Equal("This server has wormhole generators that your version can't build or paste. You have 0.10.2, the server has 0.14.0. Get that one on GitHub, under Releases.", VersionNotes.ToPlayer("0.10.2", "0.14.0").Text);
        Assert.Equal("The wormhole generators here have a storage for ice that your version doesn't know. The inventory of a ship or station with one may not open for you. You have 0.13.13, the server has 0.14.0. Get that one on GitHub, under Releases.", VersionNotes.ToPlayer("0.13.13", "0.14.0").Text);
        Assert.Contains("You have one from before 0.9.0", VersionNotes.ToPlayer(null, "0.14.0").Text);
        Assert.Equal("Not all wormhole generators of the build menu can be built or pasted here until the server is updated to 0.11.0 or later.", VersionNotes.OfServer(null).Text);
        Assert.EndsWith("to 0.11.0 or later (it has 0.10.2).", VersionNotes.OfServer("0.10.2").Text);
        Assert.True(VersionNotes.StoresIce(File.ReadAllText(Path.Combine(AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar + "tests" + Path.DirectorySeparatorChar)[0], "WormholeDrive.csproj")).Split("<Version>")[1].Split('<')[0])); // (ourselves)
        // An old server's word has no version in it, and an old game reads past ours.
        Assert.Null(News.Parse("""{"V":11,"Rules":{"ReplaceFastTravel":true}}""")!.Rules!.Plugin);
        Assert.Equal("0.10.0", News.Parse(new News { Rules = new RulesNews(true) { Plugin = "0.10.0" } }.ToJson())!.Rules!.Plugin);
    }

    /// <summary>A server before 0.9.0 says nothing of what it knows; a game before 0.9.0 reads past it.</summary>
    [Fact]
    public void What_a_server_knows_travels_with_its_rules()
    {
        string told = new News { Rules = new RulesNews(true) { Knows = [ServerWords.Shutdown] } }.ToJson();
        Assert.Equal(["shutdown"], News.Parse(told)!.Rules!.Knows!);
        Assert.Null(News.Parse("""{"V":11,"Rules":{"ReplaceFastTravel":true}}""")!.Rules!.Knows);
        Assert.Equal(11, News.Version);
    }
}
