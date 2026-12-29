using WormholeDrive.Rules;
using Xunit;
using static WormholeDrive.Tests.ShareWorld;

namespace WormholeDrive.Tests;

/// <summary>The round of a player's favourites, from a hotbar.</summary>
public class FavouriteRoundTests
{
    private static readonly string[] Stars = ["a", "b", "c"];
    private static PlaceRow Row(string id, string? why = null) => new(id, id.ToUpperInvariant(), "") { Star = true, Km = 1234, Why = why };
    private static string? Next(string? last, bool back = false, params PlaceRow[] rows) => FavouriteRound.Next(Stars, rows, last, back)?.Row.Id;
    private static readonly PlaceRow[] All = [Row("c"), Row("a"), Row("b")];

    [Fact]
    public void They_follow_each_other_as_they_were_starred_and_begin_again_at_the_end()
    {
        Assert.Equal(["a", "b", "c", "a"], [Next(null, false, All)!, Next("a", false, All)!, Next("b", false, All)!, Next("c", false, All)!]);
        Assert.Equal(["c", "b", "a", "c"], [Next(null, true, All)!, Next("c", true, All)!, Next("b", true, All)!, Next("a", true, All)!]);
        Assert.Equal("a", Next("no favourite", false, All));
    }

    [Fact]
    public void What_cant_be_flown_to_is_passed_over()
    {
        Assert.Equal("c", Next("a", false, Row("a"), Row("b", "too near: fly there"), Row("c")));
        Assert.Equal("a", Next("a", false, Row("a"), Row("b", "too far"), Row("c", "too far"))); // the only one: it stays
        Assert.Null(Next("a", false, Row("a", "x"), Row("b", "x"), Row("c", "x")));
        Assert.Null(FavouriteRound.Next([], All, null, false));
        Assert.Null(Next(null, false));
    }

    [Fact]
    public void The_screen_says_which_one_it_is() =>
        Assert.Equal("Goal: B, 1,230 km. Favourite 2 of 3.", FavouriteRound.Says(Row("b"), 2, 3));

    [Fact]
    public void The_round_goes_on_after_the_ship_has_arrived_and_after_a_restart()
    {
        var world = new ShareWorld();
        string[] ids = [world.Point(Ann, "One"), world.Point(Ann, "Two"), world.Point(Ann, "Three")];
        foreach (string id in ids)
            world.Book.Star(Ann, id);
        world.Pick(Ann, ids[0]);
        world.Goals.Reached(Ship, ids[0]);
        world.Goals.Arrived(Ship, world.Goals.Picked(Ship)!.Pick, leg: false);
        Assert.Null(world.Goals.Picked(Ship));
        world.Restart();
        var rows = world.Rows.For(Ann, Ship, new Keen.VRage.Library.Mathematics.Vector3D(3.5e6, 0, 0), true, world.Rules, [], out _);
        Assert.Equal(ids[1], FavouriteRound.Next(world.Book.Stars(Ann), rows, world.Goals.Of(Ship)!.Round, false)!.Value.Row.Id);
    }

    [Fact]
    public void A_place_that_is_shared_can_be_on_the_round_until_it_isnt_any_more()
    {
        var world = new ShareWorld();
        string home = world.SharedPoint();
        world.Book.Star(Ben, home, shared: true);
        IReadOnlyList<PlaceRow> Rows() => world.Rows.For(Ben, Ship, new Keen.VRage.Library.Mathematics.Vector3D(3.5e6, 0, 0), true, world.Rules, [], out _);
        Assert.Equal(home, FavouriteRound.Next(world.Book.Stars(Ben), Rows(), null, false)!.Value.Row.Id);
        world.Faction.Remove(Ben);
        Assert.Null(FavouriteRound.Next(world.Book.Stars(Ben), Rows(), null, false));
    }
}
