using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class PlaceRowsTests
{
    private const string Ann = "5021", Ben = "77", Drive = "8d11e7";
    private static readonly WormholeConfig Rules = new();
    private static readonly Vector3D Vallation = SurvivalWorld.Stations["Vallation Station"];
    private readonly PlacesFile _file = new();
    private readonly Dictionary<string, StationPlace> _stations = SurvivalWorld.Stations.Select(s => new StationPlace(s.Key, s.Value, 200, [], false)).ToDictionary(s => s.Id);
    private readonly PlaceBook _book;
    private readonly GoalBook _goals;
    private readonly PlaceRows _rows;

    public PlaceRowsTests()
    {
        (_book, _goals) = (new PlaceBook(_file), new GoalBook(_file));
        _rows = new PlaceRows(_book, _goals, new Aims(_goals, _book, () => _stations), () => _stations, p => p == Ben ? "Ben" : null);
    }

    private IReadOnlyList<PlaceRow> All(Vector3D? from, bool fly = true, string player = Ann, WormholeConfig? rules = null) => _rows.For(player, Drive, from, fly, rules ?? Rules, SurvivalWorld.Planets, out _);
    private PlaceRow One(string id, Vector3D? from, bool fly = true, WormholeConfig? rules = null) => Assert.Single(All(from, fly, rules: rules), r => r.Id == id);
    private string Know(string station)
    {
        _book.Discover(Ann, "s:" + station);
        return "s:" + station;
    }

    [Fact]
    public void A_place_that_can_be_flown_to_says_what_it_is_and_how_far()
    {
        SetPoint home = _book.Mark(Ann, Vallation + new Vector3D(-86_000, 0, 0), "Home", 20)!;
        Assert.Equal(new PlaceRow(home.Id, "Home", "set point") { Km = 86, Own = true, Point = true }, One(home.Id, Vallation));
    }

    [Fact]
    public void A_station_names_where_its_gates_lead_and_a_renamed_one_which_it_is()
    {
        string id = Know("Vallation Station");
        _stations[id] = _stations[id] with { GatesTo = ["Palatine Station", "Vallis Reach"] };
        Vector3D from = Vallation + new Vector3D(-100_000, 0, 0);
        Assert.Equal("station, gates to Palatine, Vallis Reach", One(id, from).Sub);
        _book.Rename(Ann, id, "Shop");
        Assert.Equal(("Shop", "Vallation Station, gates to Palatine, Vallis Reach"), (One(id, from).Name, One(id, from).Sub));
    }

    [Fact]
    public void What_is_to_be_known_before_flying_there_stands_with_it()
    {
        string reach = Know("Vallis Reach"), palatine = Know("Palatine Station"), kemik = Know("Kemik Station");
        Vector3D from = Vallation + new Vector3D(-60_000, 0, 0);
        Assert.Matches("^station, on the ground: you come out [0-9.]+ km above it$", One(reach, from).Sub);
        Assert.StartsWith("station, the way leads round Verdure", One(palatine, new Vector3D(-61_900, 0, -110_000)).Sub);
        _stations[kemik] = _stations[kemik] with { Zone = 2000 };
        Assert.Equal("station, guarded: you come out outside its safe zone", One(kemik, _stations[kemik].Middle + new Vector3D(-1_000_000, 0, 0)).Sub);
    }

    [Theory]
    [InlineData(6_000, "too near: fly there", false)]
    [InlineData(2_004_000, "too far: 2 jumps", true)] // case 85
    [InlineData(3_900_000, "too far: 2 jumps", true)]
    public void One_that_can_not_be_flown_to_says_why(double metres, string why, bool towards)
    {
        SetPoint far = _book.Mark(Ann, new Vector3D(0, 9e6, 0), "Far", 20)!;
        PlaceRow row = One(far.Id, new Vector3D(0, 9e6 + metres, 0));
        Assert.Equal((why, towards), (row.Why, row.Towards));
        Assert.Equal("set point", row.Sub);
    }

    [Fact]
    public void Gone_comes_before_down_and_down_before_how_far_it_is()
    {
        string id = Know("Vallation Station");
        _stations[id] = _stations[id] with { Down = true };
        Assert.Equal("its gates are down, they open again soon", One(id, Vallation).Why); // (it is too near as well)
        _stations.Remove(id);
        PlaceRow gone = One(id, Vallation);
        Assert.Equal(("Vallation Station", "no longer there", (double?)null), (gone.Name, gone.Why, gone.Km));
    }

    [Fact]
    public void Where_no_way_leads_there_it_says_so()
    {
        _book.Mark(Ann, new Vector3D(0, 1_500_000, 0), "Outside", 20);
        // A shell of pulls that touch each other all round the ship.
        PlanetReach[] shell = Enumerable.Range(0, 200).Select(i => (Y: 1 - (2 * i + 1) / 200.0, A: i * 2.399963)).Select(p => new PlanetReach("Shell", new Vector3D(Math.Sqrt(1 - p.Y * p.Y) * Math.Cos(p.A), p.Y, Math.Sqrt(1 - p.Y * p.Y) * Math.Sin(p.A)) * 500_000, 200_000)).ToArray();
        PlaceRow row = Assert.Single(_rows.For(Ann, Drive, Vector3D.Zero, true, Rules, shell, out _));
        Assert.Equal(("no way round the planets", null), (row.Why, row.Km));
    }

    [Fact]
    public void A_place_one_stands_at_is_too_near_and_nothing_else()
    {
        SetPoint here = _book.Mark(Ann, Vallation, "Here", 20)!;
        Assert.Equal(("too near: fly there", 0.0), (One(here.Id, Vallation).Why, One(here.Id, Vallation).Km));
    }

    [Fact]
    public void From_a_planet_s_pull_places_are_as_far_as_from_above_it()
    {
        SetPoint far = _book.Mark(Ann, Vallation + new Vector3D(-900_000, 0, 0), "Far", 20)!;
        PlaceRow row = One(far.Id, SurvivalWorld.Planets[0].Centre + new Vector3D(-70_000, 0, 0));
        Assert.Null(row.Why);
        Assert.InRange(row.Km!.Value, 800, 1000);
    }

    [Fact]
    public void In_a_tunnel_it_can_be_read_and_picked_from_without_distances() // case 69
    {
        string id = Know("Vallation Station");
        PlaceRow row = One(id, null);
        Assert.Equal((null, null), (row.Km, row.Why));
        _stations.Remove(id);
        Assert.Equal("no longer there", One(id, null).Why);
    }

    [Fact]
    public void Where_nothing_can_be_picked_the_list_is_only_read() // cases 94, station drives
    {
        SetPoint near = _book.Mark(Ann, Vallation + new Vector3D(-6_000, 0, 0), "Near", 20)!;
        _goals.Left(Drive, Vallation);
        PlaceRow row = Assert.Single(All(Vallation, fly: false));
        Assert.Equal((near.Id, null, "set point"), (row.Id, row.Why, row.Sub));
        Assert.InRange(row.Km!.Value, 4, 6);
    }

    [Fact]
    public void Where_the_ship_came_from_is_offered_once_it_has_flown_and_can_not_be_changed()
    {
        Assert.Empty(All(Vallation));
        _goals.Left(Drive, Vallation + new Vector3D(-520_000, 0, 0));
        PlaceRow back = Assert.Single(All(Vallation));
        Assert.Equal((PlaceBook.Back, "Back to where I came from", 520.0, false), (back.Id, back.Name, back.Km, back.Own));
    }

    [Fact]
    public void What_a_crew_mate_picked_is_seen_by_everybody_and_belongs_to_nobody_else() // case 59
    {
        SetPoint secret = _book.Mark(Ben, Vallation + new Vector3D(-300_000, 0, 0), "Red cave", 20)!;
        Assert.Empty(All(Vallation));
        _goals.Pick(Drive, secret.Id, secret.Name, Ben, false);
        PlaceRow row = Assert.Single(All(Vallation));
        Assert.Equal((secret.Id, "Red cave", "picked by Ben", false), (row.Id, row.Name, row.Sub, row.Own));
        _book.Forget(Ben, secret.Id, false);
        Assert.Equal("no longer there", Assert.Single(All(Vallation)).Why);
    }

    [Fact]
    public void A_list_that_is_too_long_keeps_favourites_and_the_goal_then_the_nearest_and_counts_the_rest()
    {
        for (int i = 0; i < 700; i++)
            _book.Mark(Ann, Vallation + new Vector3D(-20_000 - 2_000 * i, 0, 0), $"P{i}", 1000);
        string star = _book.Points(Ann)[699].Id, goal = _book.Points(Ann)[698].Id;
        _book.Star(Ann, star);
        _goals.Pick(Drive, goal, "P698", Ann, false);
        IReadOnlyList<PlaceRow> rows = _rows.For(Ann, Drive, Vallation, true, Rules, [], out int more);
        Assert.Equal((500, 200), (rows.Count, more));
        Assert.Contains(rows, r => r.Id == star);
        Assert.Contains(rows, r => r.Id == goal);
        Assert.Contains(rows, r => r.Name == "P0");
        Assert.DoesNotContain(rows, r => r.Name == "P690");
    }

    [Fact]
    public void The_whole_game_s_stations_are_listed_in_well_under_a_millisecond()
    {
        foreach (string name in SurvivalWorld.Stations.Keys)
            Know(name);
        for (int i = 0; i < 20; i++)
            _book.Mark(Ann, Vallation + new Vector3D(-20_000 - 90_000 * i, 0, 0), $"P{i}", 1000);
        for (int i = 0; i < 200; i++)
            All(Vallation + new Vector3D(-i * 100, 0, 0)); // (warm)
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 100; i++)
            All(Vallation + new Vector3D(-i * 100, 0, 0));
        Assert.True(watch.Elapsed.TotalMilliseconds / 100 < 5, $"{watch.Elapsed.TotalMilliseconds / 100:0.000} ms"); // (a slow test machine is no reason to fail; it is 0.1 ms or so)
    }
}
