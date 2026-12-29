using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;
using static WormholeDrive.Tests.ShareWorld;

namespace WormholeDrive.Tests;

/// <summary>A player's own GPS entries as goals.</summary>
public class GpsGoalsTests
{
    private readonly ShareWorld _world = new();
    private static readonly GpsEntry Ore = new("Ore", new Vector3D(2.5e6, 0, 0));

    public GpsGoalsTests() => _world.Gps[Ann] = [Ore, new("Cave", new Vector3D(0, 2e6, 0))];

    private PlaceRow Row(string name, string player = Ann) => _world.List(player).Single(r => r.Name == name);

    [Fact]
    public void They_stand_in_the_list_of_their_owner_and_can_be_picked()
    {
        PlaceRow row = Row("Ore");
        Assert.Equal((true, false, 1500.0, null), (row.Gps == true, row.Own, row.Km, row.Why));
        Assert.Equal((null, null), (row.Shared, row.Gives));
        Assert.DoesNotContain(_world.List(Ben), r => r.Gps == true);
        Assert.Null(_world.Aims.Find(Ben, row.Id));       // by its number neither
        _world.Pick(Ann, row.Id);
        Assert.Equal(("Ore", Ore.At), (_world.Aims.Of(Ship).Goal!.Name, _world.Aims.Of(Ship).Goal!.Where.Middle));
    }

    [Fact]
    public void One_without_a_name_or_with_an_endless_one_spoils_nobodys_list()
    {
        _world.Gps[Ben] = [new(null!, new Vector3D(3e6, 0, 0)), new(new string('x', 100_000), new Vector3D(0, 3e6, 0)), Ore];
        Assert.Equal(3, _world.List(Ben).Count(r => r.Gps == true));
        Assert.Single(_world.List(Ben), r => r.Name == "GPS");
    }

    [Fact]
    public void Nothing_can_be_done_with_them_but_fly_there()
    {
        string id = Row("Ore").Id;
        Assert.False(_world.Book.Star(Ann, id));
        Assert.False(_world.Book.Rename(Ann, id, "x"));
        Assert.False(_world.Book.Forget(Ann, id, near: false));
        Assert.Null(_world.Shares.Toggle(Ann, id));
        Assert.Equal(Offered.No, _world.Offers.Give(Ann, Ben, id, out _));
    }

    [Fact]
    public void Nothing_of_them_is_in_our_file_but_what_is_picked()
    {
        _world.List(Ann);
        Assert.DoesNotContain("Ore", _world.File.Write());
        _world.Pick(Ann, Row("Ore").Id);
        Assert.Contains("Ore", _world.File.Write());
        Assert.DoesNotContain("2500000", _world.File.Write()); // (its name, not where it is)
        Assert.DoesNotContain("Cave", _world.File.Write());
    }

    [Theory, InlineData("deleted"), InlineData("moved"), InlineData("renamed"), InlineData("switched off"), InlineData("not allowed")]
    public void One_that_is_no_longer_what_it_was_is_not_flown_to(string what)
    {
        string id = Row("Ore").Id;
        _world.Pick(Ann, id);
        if (what == "not allowed")
            _world.Rules = new WormholeConfig { OwnGpsAsGoals = false };
        else
            _world.Gps[Ann] = what switch { "moved" => [Ore with { At = Ore.At + new Vector3D(1, 0, 0) }], "renamed" => [Ore with { Name = "Iron" }], _ => [] };
        _world.Now += 1;
        Assert.Equal("Ore is gone. Pick another place.", _world.Aims.Of(Ship).Refusal);
        Assert.Equal("no longer there", _world.List(Ann).Single(r => r.Id == id).Why);
    }

    [Fact]
    public void The_goal_holds_over_a_restart()
    {
        _world.Pick(Ann, Row("Ore").Id);
        _world.Restart();
        Assert.NotNull(_world.Aims.Of(Ship).Goal);
    }

    [Fact]
    public void A_mate_aboard_reads_that_it_is_picked_and_no_more()
    {
        _world.Pick(Ann, Row("Ore").Id);
        PlaceRow row = Row("Ore", Ben);
        Assert.Equal((false, "picked by Ann"), (row.Own, row.Sub));
        Assert.Null(row.Gps);
        Assert.DoesNotContain(_world.List(Ben), r => r.Name == "Cave");
    }

    [Fact]
    public void Odd_ones_are_left_out_and_none_breaks_the_list()
    {
        _world.Gps[Ann] = [new("", new Vector3D(2e6, 0, 0)), new("a\nb", new Vector3D(2.1e6, 0, 0)), new("far", new Vector3D(1e300, 0, 0)), new("nowhere", new Vector3D(double.NaN, 0, 0)),
            new("lane", TransitLanes.PositionOf(3)), Ore, Ore];
        _world.Now += 1;
        Assert.Equal(["a b", "GPS", "Ore"], _world.List(Ann).Where(r => r.Gps == true).Select(r => r.Name).Order(StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void Hundreds_of_them_push_nothing_else_out_and_are_read_once_a_second_at_most()
    {
        _world.Gps[Ann] = Enumerable.Range(0, 900).Select(i => new GpsEntry($"G{i}", Here + new Vector3D(300_000 + i, 0, 0))).ToList();
        for (int i = 0; i < 300; i++)
            _world.Point(Ann, $"P{i}");
        _world.Now += 1;
        int before = _world.GpsRead;
        IReadOnlyList<PlaceRow> rows = _world.List(Ann);
        Assert.Equal((500, 300), (rows.Count, rows.Count(r => r.Own)));
        for (int i = 0; i < 20; i++)
            _world.List(Ann);
        Assert.Equal(before + 1, _world.GpsRead);
    }

    [Fact]
    public void A_few_stand_there_and_the_rest_once_somebody_asks_for_them()
    {
        PlaceRow Entry(int n, string? why = null) => new($"gps:{n}", $"Ore {n}", "") { Km = 100 * n, Gps = true, Why = why };
        PlaceRow[] rows = [new("p:1", "Home", "set point") { Km = 86, Own = true }, Entry(1, "too near: fly there"), .. Enumerable.Range(2, 8).Select(n => Entry(n))];
        List<string> Seen(bool gps, string? goal) => PlaceOrder.Lines(PlaceOrder.Folded(rows, gps, goal), true).Select(l => l.Row?.Name ?? l.Heading).ToList();
        Assert.Equal([PlaceOrder.Gps, "Ore 2", "Ore 3", "Ore 4", "Ore 5", "Ore 6"], Seen(false, null)[^6..]); // (the nearest that can be flown to)
        Assert.Equal([PlaceOrder.Gps, "Ore 1", "Ore 2", "Ore 3"], Seen(true, null)[^10..^6]);
        Assert.Equal(["Ore 6", "Ore 9"], Seen(false, "gps:9")[^2..]); // and what is picked is seen
        Assert.Contains("Home", Seen(false, null));
    }
}
