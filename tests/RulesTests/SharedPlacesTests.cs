using WormholeDrive.Rules;
using Xunit;
using static WormholeDrive.Tests.ShareWorld;

namespace WormholeDrive.Tests;

public class SharedPlacesTests
{
    private readonly ShareWorld _world = new();

    [Fact]
    public void A_shared_place_stands_in_the_lists_of_the_faction_and_in_nobody_elses()
    {
        string home = _world.SharedPoint();
        PlaceRow row = _world.Row(Ben, home)!;
        Assert.Equal(("Home", "from Ann: set point", true, false), (row.Name, row.Sub, row.Theirs == true, row.Own));
        Assert.Null(row.Shared);                    // not theirs to share on
        Assert.False(row.Point);                    // nor to delete
        Assert.Null(_world.Row(Dan, home));
        Assert.Null(_world.Row(Eve, home));
        Assert.Null(_world.Aims.Find(Dan, home));   // asked for by its number it doesn't exist either
        Assert.Equal((true, "set point, shared with your faction"), (_world.Row(Ann, home)!.Shared, _world.Row(Ann, home)!.Sub));
    }

    [Fact]
    public void Not_sharing_it_any_more_takes_it_out_at_once()
    {
        string home = _world.SharedPoint();
        Assert.False(_world.Shares.Toggle(Ann, home));
        Assert.Null(_world.Row(Ben, home));
        Assert.Equal((false, "set point"), (_world.Row(Ann, home)!.Shared, _world.Row(Ann, home)!.Sub));
        Assert.Empty(_world.File.Players[Ann].Mates);
    }

    [Fact]
    public void Nobody_shares_what_they_dont_know_or_only_have_from_others()
    {
        string home = _world.SharedPoint();
        Assert.Null(_world.Shares.Toggle(Ben, home));
        Assert.Null(_world.Shares.Toggle(Ben, Vallation));
        Assert.Null(_world.Shares.Toggle(Ben, "p:999"));
        Assert.Null(_world.Shares.Toggle("nobody", ""));
        Assert.Null(_world.Shares.Toggle(Ann, PlaceBook.Back));
    }

    [Fact]
    public void The_others_star_and_name_it_for_themselves()
    {
        string home = _world.SharedPoint();
        Assert.True(_world.Book.Star(Ben, home, shared: true));
        Assert.True(_world.Book.Rename(Ben, home, "Anns base", shared: true));
        Assert.Equal(("Anns base", true), (_world.Row(Ben, home)!.Name, _world.Row(Ben, home)!.Star));
        Assert.Equal(("Home", false), (_world.Row(Ann, home)!.Name, _world.Row(Ann, home)!.Star));
        Assert.Equal("Home", _world.Row(Cas, home)!.Name);
        Assert.False(_world.Book.Forget(Ben, home, near: false));
        Assert.NotNull(_world.Row(Cas, home));
    }

    [Fact]
    public void A_name_the_owner_gives_a_station_stays_theirs_and_one_for_a_point_is_seen_by_all()
    {
        _world.Book.Discover(Ann, Vallation);
        _world.Book.Rename(Ann, Vallation, "Where the loot is");
        _world.Shares.Toggle(Ann, Vallation);
        Assert.Equal("Vallation Station", _world.Row(Ben, Vallation)!.Name);
        string home = _world.SharedPoint();
        _world.Book.Rename(Ann, home, "New home");
        Assert.Equal("New home", _world.Row(Ben, home)!.Name);
    }

    [Fact]
    public void The_same_place_from_two_is_one_line()
    {
        foreach (string player in new[] { Ann, Cas })
        {
            _world.Book.Discover(player, Vallation);
            _world.Shares.Toggle(player, Vallation);
        }
        Assert.Equal("from Ann and Cas: station", _world.Row(Ben, Vallation)!.Sub);
        Assert.True(_world.Row(Ann, Vallation)!.Own);         // one's own stays one's own
        _world.Shares.Toggle(Ann, Vallation);
        Assert.Equal("from Cas: station", _world.Row(Ben, Vallation)!.Sub);
        _world.Book.Discover(Ben, Vallation);                 // they come by themselves
        Assert.Equal((true, "station"), (_world.Row(Ben, Vallation)!.Own, _world.Row(Ben, Vallation)!.Sub));
    }

    [Fact]
    public void Whoever_leaves_or_is_thrown_out_sees_nothing_of_the_others_nor_they_of_them()
    {
        string anns = _world.SharedPoint(), bens = _world.SharedPoint(Ben, "Mine");
        _world.Pick(Ben, anns);
        _world.Faction.Remove(Ben);
        Assert.Null(_world.Row(Ben, bens)!.Theirs);           // their own stays
        Assert.Null(_world.Row(Ann, bens));
        Assert.Equal("not shared any more", _world.Row(Ben, anns)!.Why);
        Assert.Null(_world.Row(Ben, anns)!.Km);               // not even how far it is
        Assert.Equal("Home isn't shared any more. Pick another place.", _world.Aims.Of(Ship).Refusal);
        Assert.Null(_world.Aims.Of(Ship).Goal);
        _world.Faction[Ben] = "Red";                          // let in again: all as before
        Assert.NotNull(_world.Row(Ann, bens));
        Assert.NotNull(_world.Aims.Of(Ship).Goal);
        Assert.Empty(_world.Ended);
    }

    [Fact]
    public void Whoever_goes_over_to_another_faction_doesnt_bring_the_places_along()
    {
        string home = _world.SharedPoint();
        _world.Faction[Ann] = "Blue";
        Assert.Null(_world.Row(Dan, home));
        Assert.Equal([(Ann, 1)], _world.Ended);
        Assert.False(_world.Row(Ann, home)!.Shared);
        _world.Shares.Toggle(Ann, home);                      // now they mean it
        Assert.NotNull(_world.Row(Dan, home));
        Assert.Null(_world.Row(Ben, home));
    }

    [Fact]
    public void Whoever_stops_sharing_among_new_people_doesnt_share_with_them_by_it()
    {
        string home = _world.SharedPoint();
        _world.Faction[Ann] = "Blue";
        Assert.False(_world.Shares.Toggle(Ann, home)); // her panel still said "Stop sharing"
        Assert.Null(_world.Row(Dan, home));
        Assert.Null(_world.Row(Ben, home));
    }

    [Fact]
    public void Somebody_new_in_the_faction_sees_what_is_shared()
    {
        string home = _world.SharedPoint();
        _world.Faction[Eve] = "Red";
        Assert.NotNull(_world.Row(Eve, home));
        Assert.Contains(Eve, _world.File.Players[Ann].Mates);
        _world.Faction.Remove(Ben);                           // and people come and go, one by one
        _world.Shares.Look(Ann);
        _world.Faction.Remove(Cas);
        _world.Shares.Look(Ann);
        Assert.NotNull(_world.Row(Eve, home));
        Assert.Empty(_world.Ended);
    }

    [Fact]
    public void Sharing_alone_waits_for_the_first_mate()
    {
        string cave = _world.SharedPoint(Eve, "Cave");
        Assert.False(_world.Shares.HasMates(Eve));
        _world.Shares.Look(Eve);
        Assert.True(_world.Row(Eve, cave)!.Shared);
        _world.Faction[Eve] = "Blue";
        Assert.NotNull(_world.Row(Dan, cave));
    }

    [Fact]
    public void A_place_deleted_by_its_owner_is_gone_for_whoever_flies_there()
    {
        string home = _world.SharedPoint();
        _world.Book.Star(Ben, home, shared: true);
        _world.Book.Rename(Ben, home, "Anns base", shared: true);
        _world.Pick(Ben, home);
        _world.Book.Forget(Ann, home, near: false);
        Assert.Equal("Anns base is gone. Pick another place.", _world.Aims.Of(Ship).Refusal);
        Assert.Equal("no longer there", _world.Row(Ben, home)!.Why);
        _world.Shares.Tidy();
        Assert.Empty(_world.File.Players[Ben].Stars);
        Assert.Empty(_world.File.Players[Ben].Names);
        Assert.Empty(_world.File.Players[Ann].Shared);
    }

    [Fact]
    public void It_is_kept_over_a_restart_also_from_somebody_who_is_away()
    {
        string home = _world.SharedPoint();
        _world.Pick(Ben, home);
        _world.Restart();
        Assert.NotNull(_world.Row(Ben, home));
        Assert.Equal(Ann, _world.Goals.Picked(Ship)!.From);
        _world.Faction.Remove(Ben);
        Assert.Contains("isn't shared", _world.Aims.Of(Ship).Refusal);
    }

    [Fact]
    public void A_server_that_doesnt_want_it_shows_nothing_shared_and_offers_no_button()
    {
        string home = _world.SharedPoint();
        _world.Pick(Ben, home);
        _world.Rules = new WormholeConfig { SharePlaces = false };
        Assert.DoesNotContain(_world.List(Ben), r => r.Theirs == true);
        Assert.Null(_world.Row(Ann, home)!.Shared);
        Assert.Null(_world.Shares.Toggle(Ann, home));
        Assert.NotNull(_world.Aims.Of(Ship).Refusal);
        _world.Rules = new WormholeConfig();
        Assert.NotNull(_world.Row(Ben, home));
    }

    private void Share(string id) => _world.File.Players[Ann].Shared.Add(id);

    [Fact]
    public void Hundreds_of_shared_places_push_nobodys_own_ones_out()
    {
        for (int i = 0; i < 700; i++)
            Share(_world.Point(Ann, $"Point {i}")); // (as a file may have them)
        _world.Shares.Look(Ann);
        var far = new Keen.VRage.Library.Mathematics.Vector3D(9e8, 0, 0);
        string own = _world.Book.Mark(Ben, far, "Far away", 20)!.Id;
        IReadOnlyList<PlaceRow> rows = _world.Rows.For(Ben, Ship, Here, true, _world.Rules, [], out int more);
        Assert.Equal((500, 201), (rows.Count, more));
        Assert.Contains(rows, r => r.Id == own);
        Assert.Equal(rows.Count, rows.Select(r => r.Id).Distinct().Count());
    }

    [Fact]
    public void A_big_faction_is_remembered_by_a_few_of_its_people()
    {
        List<string> many = Enumerable.Range(0, 300).Select(i => $"9{i:000}").ToList();
        var faction = many.ToDictionary(p => p, _ => "Red");
        var file = new PlacesFile();
        var book = new PlaceBook(file);
        var shares = new SharedPlaces(file, book, () => new WormholeConfig(), (a, b) => a == b || faction[a] == faction[b], () => many);
        string id = book.Mark(many[0], Here, "Home", 20)!.Id;
        Assert.True(shares.Toggle(many[0], id));
        Assert.Equal(20, file.Players[many[0]].Mates.Count);
        Assert.Equal(many[0], shares.From(many[299], id));
        faction[many[0]] = "Blue";
        faction[many[299]] = "Blue";
        Assert.Null(shares.From(many[299], id));
    }

    [Theory, InlineData(true, "from Ann", true), InlineData(false, "from Ann", true), InlineData(null, "", false)]
    public void A_shared_gate_reads_as_its_owner_lets_whoever_looks_read_it(bool? byName, string from, bool seen)
    {
        // Dan's gate, found by Ann, who shares it with Ben.
        _world.Sights.See(new GateSeen("d1", "Dans Den", Dan, new(5e6, 0, 0), new(5e6, 0, 0), 0, true), GateState.Open, "");
        _world.Sights.Surveyed = true;
        string id = _world.Gates.IdOf("d1")!;
        _world.Sights.ComesBy(Ann, id);
        Assert.True(_world.Shares.Toggle(Ann, id));
        _world.Gates.Choose(id, byName switch { true => GateMark.ByName, false => GateMark.ByCode, null => GateMark.OwnOnly });
        PlaceRow? row = _world.Row(Ben, id);
        Assert.Equal(seen, row != null);
        if (row != null)
        {
            Assert.StartsWith(from, row.Sub);
            Assert.Equal(byName == true, row.Name.Contains("Dans Den"));
        }
        else
            Assert.Null(_world.Shares.Toggle(Ann, id)); // nor can it be shared
    }

    [Fact]
    public void A_file_somebody_had_their_hands_in_costs_only_what_makes_no_sense()
    {
        PlacesFile file = PlacesFile.Read("""{"Players":{"1":{"Shared":null,"Mates":["2",null,"2"]},"2":{"Shared":["p:9","p:9",""],"Points":[{"Id":"p:1","Name":"a","At":{"X":1,"Y":2,"Z":3}}]}}}""")!;
        Assert.Empty(file.Players["1"].Shared);
        var shares = new SharedPlaces(file, new PlaceBook(file), () => new WormholeConfig(), (_, _) => true, () => ["1", "2"]);
        Assert.Empty(shares.For("1"));
        shares.Tidy();
        Assert.Empty(file.Players["2"].Shared);
    }
}
