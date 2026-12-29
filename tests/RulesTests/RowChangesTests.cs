using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class RowChangesTests
{
    private static readonly PlacesHead Head = new("p:1") { Antenna = "Antenna: working.", Marks = true };
    private readonly RowChanges _server = new(3, "8d11e7");
    private readonly PlaceList _game = new();

    private static PlaceRow Row(int i, double km) => new($"p:{i}", $"Place number {i}", "set point") { Km = km, Own = true, Point = true };
    private static T Travels<T>(T news, Func<News, T?> of) where T : class => of(News.Parse(new News { Places = news as PlacesNews, PlaceChanges = news as PlaceChanges }.ToJson())!)!;
    private void Send(PlacesHead head, params PlaceRow[] rows)
    {
        if (_server.Next(head, rows) is { } changes)
            Assert.True(_game.Take(Travels(changes, n => n.PlaceChanges)));
        Assert.Equal(rows.OrderBy(r => r.Id), _game.Rows.OrderBy(r => r.Id));
        Assert.Equal(head, _game.Head);
    }

    private void Begin(params PlaceRow[] rows) => _game.Take(Travels(_server.Whole(Head, rows), n => n.Places));

    [Fact]
    public void Whatever_changes_the_game_ends_up_with_the_server_s_list()
    {
        Begin(Row(1, 10), Row(2, 20), Row(3, 30));
        Send(Head, Row(1, 11), Row(2, 20), Row(3, 30));
        Send(Head, Row(1, 11), Row(3, 31));                                     // one gone, one further
        Send(Head, Row(1, 11), Row(3, 31), Row(2, 25));                         // and back
        Send(Head, Row(1, 12), Row(3, 32), Row(2, 26));                         // its new number is the right one
        Send(Head with { Goal = "p:2" }, Row(1, 12), Row(3, 32) with { Why = "too far: 2 jumps" }, Row(2, 26) with { Star = true });
        Send(Head with { Goal = null, More = 4 }, Row(1, 12) with { Km = null }, Row(2, 26));
        Send(Head, Row(1, 13), Row(2, 26));                                     // out of the tunnel again
        Send(Head);
    }

    [Fact]
    public void At_random_too()
    {
        var chance = new Random(7);
        Begin(Enumerable.Range(0, 30).Select(i => Row(i, i)).ToArray());
        for (int step = 0; step < 300; step++)
            Send(Head, Enumerable.Range(0, 40).Where(_ => chance.Next(10) > 0).Select(i => Row(i, chance.Next(3) + 100 * i) with { Star = chance.Next(20) == 0 }).ToArray());
    }

    [Fact]
    public void Nothing_is_said_while_nothing_changes()
    {
        Begin(Row(1, 10));
        Assert.Null(_server.Next(Head, [Row(1, 10)]));
        Assert.Null(_server.Next(Head with { }, [Row(1, 10)]));
    }

    [Fact]
    public void Changes_of_another_list_are_left_alone()
    {
        Assert.False(_game.Take(new PlaceChanges(3) { Rows = [Row(1, 1)] })); // (the list itself never came)
        Begin(Row(1, 10));
        Assert.False(_game.Take(new PlaceChanges(4) { Gone = ["p:1"] }));
        Assert.Single(_game.Rows);
        Assert.True(_game.Take(new PlaceChanges(3) { Km = [[99, 1], [-1, 2], [0]], Gone = ["p:77"] })); // (numbers that mean nothing do nothing)
        Assert.Equal(Row(1, 10), Assert.Single(_game.Rows));
    }

    [Fact]
    public void Five_hundred_rows_in_a_moving_ship_stay_below_two_kilobytes_a_second() // C8
    {
        PlaceRow[] At(int step) => Enumerable.Range(0, 500).Select(i => Row(i, 100 + 3 * i + step)).ToArray(); // all of them change every time
        int whole = new News { Places = _server.Whole(Head, At(0)) }.ToJson().Length;
        Assert.InRange(whole, 20_000, 100_000); // (one message holds 512 KB)
        for (int step = 1; step < 5; step++)
            Assert.InRange(new News { PlaceChanges = _server.Next(Head, At(step)) }.ToJson().Length / 3, 100, 2048); // every 3 s
    }
}
