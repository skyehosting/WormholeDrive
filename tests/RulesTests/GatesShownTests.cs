using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;
using static WormholeDrive.Tests.GateWorld;

namespace WormholeDrive.Tests;

public class GatesShownTests
{
    private const string Second = "second drive", Third = "third drive";
    private readonly GateWorld _world = new();

    [Fact]
    public void A_players_station_stands_in_their_ships_list_only_while_a_wormhole_stands_there()
    {
        string id = _world.See();
        Assert.NotNull(_world.Row(Ann, id));
        _world.See(state: GateState.Shut);
        Assert.Null(_world.Row(Ann, id));
        Assert.Null(_world.Row(Cas, id));
        _world.See(state: GateState.Down);
        Assert.Null(_world.Row(Ann, id));
        _world.See();
        Assert.NotNull(_world.Row(Ann, id));
        _world.Sights.Lost(AnnsDrive);
        Assert.Null(_world.Row(Ann, id));
    }

    [Fact]
    public void Two_drives_on_one_station_are_one_entry()
    {
        string one = _world.See(), two = _world.See(Second);
        Assert.NotEqual(one, two);
        Assert.Single(_world.List(Ann), r => Aims.IsGate(r.Id));
        _world.See(state: GateState.Shut);
        Assert.Equal(two, Assert.Single(_world.List(Ann), r => Aims.IsGate(r.Id)).Id);
        _world.See(Second, GateState.Shut);
        Assert.DoesNotContain(_world.List(Ann), r => Aims.IsGate(r.Id));
        Assert.Equal(2, _world.List(Ann, shut: true).Count(r => Aims.IsGate(r.Id)));
    }

    [Fact]
    public void The_favourite_stands_for_its_station()
    {
        _world.See();
        string two = _world.See(Second);
        _world.Book.Star(Ann, two);
        Assert.Equal(two, Assert.Single(_world.List(Ann), r => Aims.IsGate(r.Id)).Id);
    }

    [Fact]
    public void Stations_of_one_name_in_two_places_are_two()
    {
        _world.See();
        _world.See(Second, at: Outpost);
        _world.See(Third, at: Harbour + new Vector3D(0, 0, 400));
        Assert.Equal(3, _world.List(Ann).Count(r => Aims.IsGate(r.Id)));
    }

    [Fact]
    public void What_is_picked_stays_in_the_list_and_says_why_it_cannot_be_flown_to()
    {
        string id = _world.See();
        _world.Goals.Pick(Ship, id, Base, Ann, false);
        _world.See(state: GateState.Shut);
        Assert.Equal("its gate is shut", _world.Row(Ann, id)!.Why);
    }

    [Fact]
    public void A_station_drives_list_names_every_station_once_open_or_not()
    {
        _world.See(state: GateState.Open);
        _world.See(Second);
        _world.See(state: GateState.Shut);
        _world.See(Second, GateState.Shut);
        Assert.Single(_world.Rows.For(Ann, FarDrive, Away, false, Settings, [], out _), r => Aims.IsGate(r.Id));
    }

    [Fact]
    public void What_was_noticed_of_ones_own_gates_adds_no_entries()
    {
        var heard = new SignatureWorld { Faction = { [Ann] = "red", [Cas] = "red" } };
        var rows = new PlaceRows(_world.Book, _world.Goals, _world.Aims, () => new Dictionary<string, StationPlace>(), _ => null, heard.Watch);
        List<string> Lines(string player) => PlaceOrder.Lines(rows.For(player, Ship, Away, true, Settings, [], out _), true).Skip(1).Select(l => l.Row?.Name ?? l.Heading).ToList();
        _world.See();
        _world.See(Second);
        heard.Watch.Gate(1, new Whose(AnnsDrive, Ann, Base), Harbour, 25, [Ann, Ben]);
        heard.Watch.Gate(2, new Whose(Second, Ann, Base), Harbour, 25, [Ann, Ben]);
        Assert.Equal([PlaceOrder.Signatures, Base], Lines(Ann));
        Assert.Equal([PlaceOrder.Signatures, Base], Lines(Cas));
        Assert.Equal(3, Lines(Ben).Count); // (a stranger has only what they noticed)
        heard.Watch.Pass(2, heard.Here, heard.Standing); // (neither stands any more)
        _world.See(state: GateState.Shut);
        _world.See(Second, GateState.Shut);
        Assert.Empty(Lines(Ann));
        Assert.Equal(PlaceOrder.Closed, Lines(Ben)[0]);
        _world.Goals.Pick(Ship, heard.Watch.Book.KnownBy(Ann).First().Trace.Id, "x", Ann, false);
        Assert.Equal(2, Lines(Ann).Count); // (what is picked stays)
    }

    [Fact]
    public void A_stranger_cannot_tell_from_the_list_whether_it_is_open()
    {
        string id = _world.FoundByBen();
        PlaceRow before = _world.Row(Ben, id)!;
        _world.See(state: GateState.Shut);
        Assert.Equal(before, _world.Row(Ben, id));
    }

    [Fact]
    public void As_a_world_begins_those_not_looked_at_yet_stand_there()
    {
        string id = _world.See();
        _world.Restart();
        Assert.NotNull(_world.Row(Ann, id));
        _world.Sights.Surveyed = true;
        Assert.Null(_world.Row(Ann, id));
    }
}
