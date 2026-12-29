using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Where the game's fast travel stays, and where no gate of the server's stands.</summary>
public class FastTravelTests
{
    private static readonly GateLink[] Gated = [new("Alpha", "Bravo")];

    [Fact]
    public void Without_the_network_all_of_it_is_off_or_none_as_ever()
    {
        Assert.True(FastTravelRule.Refused(true, null, "Alpha", "Bravo"));
        Assert.True(FastTravelRule.Refused(true, null, "Alpha", "Caligo"));
        Assert.False(FastTravelRule.Refused(false, null, "Alpha", "Bravo"));
        Assert.False(FastTravelRule.Refused(false, Gated, "Alpha", "Bravo"));
    }

    [Fact]
    public void With_it_fast_travel_stays_where_no_gate_stands()
    {
        Assert.True(FastTravelRule.Refused(true, Gated, "Alpha", "Bravo"));
        Assert.True(FastTravelRule.Refused(true, Gated, "bravo", "ALPHA"));
        Assert.False(FastTravelRule.Refused(true, Gated, "Alpha", "Caligo"));   // a station its sector's main one alone leads to
        Assert.False(FastTravelRule.Refused(true, Gated, "Caligo", "Alpha"));
        Assert.False(FastTravelRule.Refused(true, [], "Alpha", "Bravo"));
        Assert.True(FastTravelRule.Refused(true, Gated, null, "Caligo"));       // nobody knows where the player is
    }

    [Fact]
    public void The_players_games_are_told()
    {
        RulesNews told = News.Parse(new News { Rules = new RulesNews(true) { Gated = Gated } }.ToJson())!.Rules!;
        Assert.Equal(Gated, told.Gated);
        Assert.Null(News.Parse(new Released.News { Rules = new Released.RulesNews(true) }.ToJson())!.Rules!.Gated);  // a server of 0.8.33: all of it off, as there
        Assert.True(Released.News.Parse(new News { Rules = new RulesNews(true) { Gated = Gated } }.ToJson())!.Rules!.ReplaceFastTravel);
    }

    [Fact]
    public void No_gate_stands_in_gravity()
    {
        PlanetReach[] planets = [new("Vallation", new Vector3D(0, 0, 0), 60_000)];
        GateSpot At(double height) => new(new Vector3D(60_000 + height, 0, 0), new Vector3D(1, 0, 0), default, false);
        Assert.False(At(289).InGravity(25, planets));   // the nearest of those in the game's own world
        Assert.True(At(20).InGravity(25, planets));     // its edge would reach in
        Assert.True(At(-500).InGravity(25, planets));
        Assert.False(At(-500).InGravity(25, []));
    }
}
