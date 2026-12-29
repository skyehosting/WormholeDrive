using System.Text.Json;
using System.Text.Json.Serialization;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What can go wrong between picking a place and being there.</summary>
public class PlacesTroubleTests
{
    private static readonly JsonSerializerOptions Options = new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    private const string Ann = "5021", Drive = "8d11e7", Vallation = "s:Vallation Station";
    private readonly Dictionary<string, StationPlace> _stations = SurvivalWorld.Stations.Select(s => new StationPlace(s.Key, s.Value, 200, [], false)).ToDictionary(s => s.Id);

    private Aims AimsOf(PlacesFile file) => new(new GoalBook(file), new PlaceBook(file), () => _stations);
    private static TripNote Note(FlightGoal goal) => new(8, 40, 300, 100, 5, 2, 30, 3, 50, 60, false, new Vector3D(1, 2, 3), 25, 50, 1200, [], []) { Goal = goal.Note };

    [Fact]
    public void A_goal_that_goes_away_in_mid_flight_changes_nothing_for_those_inside()
    {
        var file = new PlacesFile();
        SetPoint home = new PlaceBook(file).Mark(Ann, new Vector3D(5e6, 0, 0), "Home", 20)!;
        new GoalBook(file).Pick(Drive, home.Id, home.Name, Ann, false);
        FlightGoal flown = AimsOf(file).Of(Drive).Goal!; // the wormhole opens, and they go in
        new PlaceBook(file).Forget(Ann, home.Id, near: false);
        Assert.Equal((home.At, "Home"), ((Spot)flown.Where.Middle, flown.Name));      // where they come out was settled then
        Assert.Contains("gone", AimsOf(file).Of(Drive).Refusal);                       // but nobody follows
        new GoalBook(file).Arrived(Drive, flown.Pick, leg: false);
        Assert.Equal(default, AimsOf(file).Of(Drive));                                // once there, the drive is free again
    }

    [Fact]
    public void Another_pick_made_on_the_way_is_not_used_up_by_arriving()
    {
        var file = new PlacesFile();
        var book = new PlaceBook(file);
        book.Discover(Ann, Vallation);
        SetPoint home = book.Mark(Ann, new Vector3D(5e6, 0, 0), "Home", 20)!;
        new GoalBook(file).Pick(Drive, home.Id, home.Name, Ann, false);
        FlightGoal flown = AimsOf(file).Of(Drive).Goal!;
        new GoalBook(file).Pick(Drive, Vallation, "Vallation Station", Ann, false);
        new GoalBook(file).Arrived(Drive, flown.Pick, leg: false);
        Assert.Equal(Vallation, AimsOf(file).Of(Drive).Goal!.Id);
    }

    [Fact]
    public void After_a_restart_in_mid_trip_the_ship_still_knows_where_it_goes_and_the_drive_is_free_once_there()
    {
        var file = new PlacesFile();
        new PlaceBook(file).Discover(Ann, Vallation);
        new GoalBook(file).Pick(Drive, Vallation, "Vallation Station", Ann, true);
        FlightGoal flown = AimsOf(file).Of(Drive).Goal!;

        PlacesFile later = PlacesFile.Read(file.Write())!;
        FlightGoal again = FlightGoal.From(JsonSerializer.Deserialize<TripNote>(JsonSerializer.Serialize(Note(flown), Options), Options)!.Goal)!;
        Assert.Equal(flown, again);
        new GoalBook(later).Arrived(Drive, again.Pick, leg: true);
        Assert.Equal(Vallation, AimsOf(later).Of(Drive).Goal!.Id);     // one leg of several: it goes on
        new GoalBook(later).Arrived(Drive, again.Pick, leg: false);
        Assert.Null(AimsOf(later).Of(Drive).Goal);
        Assert.True(new GoalBook(later).Pick(Drive, Vallation, "x", Ann, false).Pick > flown.Pick); // a number is never given twice
    }

    [Fact]
    public void A_save_that_lost_its_places_still_brings_the_ship_there()
    {
        var goal = new FlightGoal(Vallation, "Vallation Station", new Goal(SurvivalWorld.Stations["Vallation Station"], GoalKind.Station, 200), false, 12) { Drive = Drive };
        var empty = PlacesFile.Read("")!;
        FlightGoal again = FlightGoal.From(JsonSerializer.Deserialize<TripNote>(JsonSerializer.Serialize(Note(goal), Options), Options)!.Goal)!;
        new GoalBook(empty).Arrived(Drive, again.Pick, leg: false); // (nothing to use up, and no harm)
        Assert.Equal(default, AimsOf(empty).Of(Drive));
        Assert.Empty(empty.Drives);
    }

    [Fact]
    public void Who_leaves_and_comes_back_finds_the_list_as_it_was()
    {
        var file = new PlacesFile();
        var book = new PlaceBook(file);
        book.Discover(Ann, Vallation);
        book.Star(Ann, Vallation);
        book.Rename(Ann, Vallation, "Shop");
        SetPoint home = book.Mark(Ann, new Vector3D(1, 2, 3), "Home", 20)!;
        for (int day = 0; day < 60; day++)
            new PlaceBook(file = PlacesFile.Read(file.Write())!).Pass(86_400, new HashSet<string>(), days: 0);
        Assert.Equal(60 * 86_400, file.Players[Ann].Away);
        book = new PlaceBook(file);
        Assert.Equal(("Shop", true, home), (book.NameOf(Ann, Vallation), book.Starred(Ann, Vallation), Assert.Single(book.Points(Ann))));
        Assert.Equal(Discovery.Known, book.Discover(Ann, Vallation));
        book.Pass(1, new HashSet<string> { Ann }, days: 30);
        Assert.Equal(0, file.Players[Ann].Away);
    }

    [Fact]
    public void A_list_from_before_one_left_is_never_mixed_with_the_new_one()
    {
        PlaceRow home = new("p:1", "Home", "set point") { Km = 10, Own = true }, shop = new("p:2", "Shop", "set point") { Km = 20, Own = true };
        var head = new PlacesHead((string?)null);
        var before = new RowChanges(4, Drive);
        var after = new RowChanges(5, Drive);
        var game = new PlaceList();
        game.Take(before.Whole(head, [home]));
        PlaceChanges late = before.Next(head, [home with { Km = 99 }])!;
        game.Take(after.Whole(head, [shop, home]));
        Assert.False(game.Take(late)); // (it overtook, or came from the drive looked at before)
        Assert.Equal([shop, home], game.Rows);
    }

    [Theory]
    [InlineData("1e300")]
    [InlineData("-1e13")]
    [InlineData("\"Infinity\"")]
    public void A_point_nowhere_in_the_world_is_dropped(string x)
    {
        PlacesFile file = PlacesFile.Read($$"""{"Players":{"5021":{"Points":[{"Id":"p:9","Name":"far","At":{"X":{{x}},"Y":2,"Z":3} },{"Id":"p:4","Name":"near","At":{"X":1,"Y":2,"Z":3} }]} } }""")!;
        Assert.Equal("near", Assert.Single(file.Players["5021"].Points).Name);
    }

    [Fact]
    public void An_older_game_takes_no_notice_of_the_list_and_the_marks()
    {
        News all = new()
        {
            Places = new PlacesNews(1, Drive, new PlacesHead("p:1") { Marks = true }, [new PlaceRow("p:1", "Home", "set point") { Km = 10, Own = true }]),
            PlaceChanges = new PlaceChanges(1) { Gone = ["p:1"], Km = [[0, 5]] }, Way = new WayNews("p:1", "Home", new Vector3D(1, 2, 3)) { Seconds = 60 },
        };
        Released.News old = Assert.IsType<Released.News>(Released.News.Parse(all.ToJson()));
        Assert.True(old is { Mouth: null, Ride: null, Notice: null, Rules: null });
        // And where nobody asks for a list, what goes over the network is what always did.
        string plain = new News { Closing = new MouthClosing(5, 9) }.ToJson();
        Assert.DoesNotContain("Place", plain);
        Assert.DoesNotContain("Way", plain);
        Assert.Equal(new Released.News { Closing = new Released.MouthClosing(5, 9) }.ToJson(), plain);
    }

    [Fact]
    public void An_older_server_carries_on_with_the_note_of_a_ship_on_its_way_to_a_place()
    {
        var goal = new FlightGoal("p:7", "Home", new Goal(new Vector3D(1, 2, 3), GoalKind.Point), true, 12) { Drive = Drive };
        TripNote note = Note(goal) with { Way = new Vector3D(0, 0, 1) };
        Released.TripNote old = Assert.IsType<Released.TripNote>(JsonSerializer.Deserialize<Released.TripNote>(JsonSerializer.Serialize(note, Options), Options));
        Assert.Equal(note.Along(30), old.Along(30));
    }
}
