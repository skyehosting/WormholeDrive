using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class AimsTests
{
    private const string Ann = "5021", Ben = "77", Drive = "8d11e7", Vallation = "s:Vallation Station";
    private readonly PlacesFile _file = new();
    private readonly Dictionary<string, StationPlace> _stations = SurvivalWorld.Stations.Select(s => new StationPlace(s.Key, s.Value, 200, [], false)).ToDictionary(s => s.Id);
    private PlaceBook Book => new(_file);
    private GoalBook Goals => new(_file);
    private Aims Aims => new(Goals, Book, () => _stations);

    [Fact]
    public void With_nothing_picked_there_is_no_goal_and_nothing_to_refuse() => Assert.Equal(default, Aims.Of(Drive));

    [Fact]
    public void A_picked_station_is_the_goal_wherever_it_is_now()
    {
        Book.Discover(Ann, Vallation);
        DriveGoal pick = Goals.Pick(Drive, Vallation, "Vallation Station", Ann, towards: false);
        FlightGoal goal = Aims.Of(Drive).Goal!;
        Assert.Equal((GoalKind.Station, 200.0, pick.Pick, Drive), (goal.Where.Kind, goal.Where.Zone, goal.Pick, goal.Drive));
        Assert.Equal(SurvivalWorld.Stations["Vallation Station"], goal.Where.Middle);
        Book.Rename(Ann, Vallation, "Shop");
        Assert.Equal("Shop", Aims.Of(Drive).Goal!.Name);
    }

    [Fact]
    public void A_point_deleted_while_it_is_the_goal_is_refused_by_name_as_often_as_one_asks() // case 58
    {
        SetPoint home = Book.Mark(Ann, new Vector3D(1, 2, 3), "Home", 20)!;
        Goals.Pick(Drive, home.Id, home.Name, Ann, false);
        Book.Forget(Ann, home.Id, near: false);
        for (int i = 0; i < 3; i++)
            Assert.Equal(new Aim(null, "Home is gone. Pick another place."), Aims.Of(Drive));
    }

    [Fact]
    public void A_station_that_an_update_took_away_is_gone_and_one_without_a_standing_gate_is_down() // cases 52, 53
    {
        Book.Discover(Ann, Vallation);
        Goals.Pick(Drive, Vallation, "Vallation Station", Ann, false);
        _stations[Vallation] = _stations[Vallation] with { Down = true };
        Assert.Equal(new Aim(null, "The gates of Vallation Station are down. They open again soon."), Aims.Of(Drive));
        _stations.Remove(Vallation);
        Assert.Equal(new Aim(null, "Vallation Station is gone. Pick another place."), Aims.Of(Drive));
        Assert.Equal(PlaceState.Gone, Aims.Find(Ann, Vallation)!.Value.State);
    }

    [Fact]
    public void Nobody_finds_what_only_others_know() // case 65
    {
        SetPoint home = Book.Mark(Ann, new Vector3D(1, 2, 3), "Home", 20)!;
        Book.Discover(Ann, Vallation);
        Assert.Null(Aims.Find(Ben, home.Id));
        Assert.Null(Aims.Find(Ben, Vallation));
        Assert.Null(Aims.Find(Ben, "p:99999"));
        Assert.Null(Aims.Find(Ben, "nonsense"));
    }

    [Fact]
    public void The_way_back_leads_where_it_did_as_it_was_picked()
    {
        Goals.Left(Drive, new Vector3D(100, 0, 0));
        Goals.Pick(Drive, PlaceBook.Back, Aims.BackName, Ann, false);
        Goals.Left(Drive, new Vector3D(900_000, 0, 0)); // on the way back it goes into a tunnel again, and is dropped out of it
        Assert.Equal(new Vector3D(100, 0, 0), Aims.Of(Drive).Goal!.Where.Middle);
        Goals.Pick(Drive, PlaceBook.Back, Aims.BackName, Ann, false); // picked again: the newest
        Assert.Equal(new Vector3D(900_000, 0, 0), Aims.Of(Drive).Goal!.Where.Middle);
        Goals.Ahead(Drive);
        Assert.Null(Goals.Of(Drive)!.At);
        PlacesFile again = PlacesFile.Read(_file.Write())!;
        Assert.Equal(new Vector3D(900_000, 0, 0), (Vector3D)again.Drives[Drive].Back!.Value);
    }

    [Fact]
    public void A_goal_in_a_trips_note_is_the_same_after_a_restart_and_older_notes_have_none()
    {
        var goal = new FlightGoal("p:7", "Home", new Goal(new Vector3D(1, 2, 3), GoalKind.Point), true, 12) { Drive = Drive };
        var note = new TripNote(0, 20, 100, 0, 0, 0, 50, 1, 10, 76, false, new Spot(0, 0, 0), 25, 76, 500, [], []);
        TripNote Again(TripNote one) => System.Text.Json.JsonSerializer.Deserialize<TripNote>(System.Text.Json.JsonSerializer.Serialize(one))!;
        Assert.Equal(goal, FlightGoal.From(Again(note with { Goal = goal.Note }).Goal));
        Assert.DoesNotContain("Goal", System.Text.Json.JsonSerializer.Serialize(note));
        Assert.Null(FlightGoal.From(Again(note).Goal));
    }
}
