using System.Text.Json;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;
using static WormholeDrive.Tests.ShareWorld;

namespace WormholeDrive.Tests;

/// <summary>What can go wrong while places go from one player to another.</summary>
public class ShareTroubleTests
{
    private readonly ShareWorld _world = new();

    [Fact]
    public void Whoever_still_has_the_panel_open_is_told_which_drive_is_not_theirs_to_use_any_more() =>
        Assert.Equal("Old Faithful isn't shared with you any more.", ShareTexts.NotAnyMore("Old Faithful"));

    [Fact]
    public void One_player_shares_so_many_and_no_more_and_can_stop_at_any_time()
    {
        List<string> points = Enumerable.Range(0, SharedPlaces.Most + 5).Select(i => _world.SharedPoint(Ann, $"P{i}")).ToList();
        Assert.Equal(SharedPlaces.Most, _world.File.Players[Ann].Shared.Count);
        Assert.False(_world.Shares.HasRoom(Ann));
        Assert.Null(_world.Shares.Toggle(Ann, points[^1]));
        Assert.False(_world.Shares.Toggle(Ann, points[0]));
        Assert.True(_world.Shares.Toggle(Ann, points[^1]));
    }

    [Fact]
    public void However_much_a_whole_faction_shares_one_list_looks_at_so_much_and_no_more()
    {
        List<string> many = Enumerable.Range(0, 50).Select(i => $"9{i:000}").ToList();
        var file = new PlacesFile();
        var book = new PlaceBook(file);
        var shares = new SharedPlaces(file, book, () => new WormholeConfig(), (_, _) => true, () => many);
        foreach (string player in many)
            for (int i = 0; i < 40; i++)
                shares.Toggle(player, book.Mark(player, Here, "x", 100)!.Id);
        Assert.Equal(SharedPlaces.MostSeen, shares.For("somebody").Count);
        string last = book.Points(many[^1])[^1].Id;
        Assert.Equal(many[^1], shares.From("somebody", last)); // (one that is picked is found all the same)
    }

    [Fact]
    public void Thrown_out_with_the_goal_set_nothing_opens_and_nobody_reads_how_far_it_is()
    {
        string home = _world.SharedPoint();
        _world.Pick(Ben, home);
        _world.Faction[Ben] = "Blue";
        Assert.Equal((null, "Home isn't shared any more. Pick another place."), (_world.Aims.Of(Ship).Goal, _world.Aims.Of(Ship).Refusal));
        foreach (string reader in new[] { Ben, Dan, Eve })
            Assert.Null(_world.Row(reader, home)!.Km);
        Assert.NotNull(_world.Row(Ann, home)!.Km); // it is hers
    }

    [Fact]
    public void One_who_shares_it_too_keeps_it_there()
    {
        foreach (string player in new[] { Ann, Cas })
        {
            _world.Book.Discover(player, Vallation);
            _world.Shares.Toggle(player, Vallation);
        }
        _world.Pick(Ben, Vallation);
        _world.Book.Forget(Ann, Vallation, near: false);
        Assert.NotNull(_world.Aims.Of(Ship).Goal);
        _world.Shares.Toggle(Cas, Vallation);
        Assert.Null(_world.Aims.Of(Ship).Goal);
        _world.Book.Discover(Ben, Vallation);     // found by himself since: his own
        Assert.NotNull(_world.Aims.Of(Ship).Goal);
    }

    [Fact]
    public void A_shared_gate_that_its_owner_closes_is_shut_to_whoever_set_a_drive_to_it()
    {
        string gate = _world.Gate(Dan, GateMark.ByName);
        _world.Sights.ComesBy(Ann, gate);
        _world.Shares.Toggle(Ann, gate);
        _world.Pick(Ben, gate);
        Assert.NotNull(_world.Aims.Of(Ship).Goal);
        _world.Gates.Choose(gate, GateMark.OwnOnly);
        Assert.Null(_world.Aims.Of(Ship).Goal);
        Assert.Null(_world.Aims.Find(Ben, gate));
        PlaceRow row = _world.List(Ben).Single(r => r.Sub.Contains("picked by"));
        Assert.Equal((GateSights.Hidden, (double?)null), (row.Id, row.Km));
        Assert.DoesNotContain("Den", row.Name);
        Assert.Equal("no answer", _world.Row(Ann, gate)!.Why);
        Assert.DoesNotContain("shared", _world.Row(Ann, gate)!.Sub);
    }

    [Fact]
    public void A_gate_no_longer_shared_isnt_measured_for_whoever_had_it_from_there()
    {
        string gate = _world.Gate(Dan, GateMark.ByCode);
        _world.Sights.ComesBy(Ann, gate);
        _world.Shares.Toggle(Ann, gate);
        _world.Pick(Ben, gate);
        _world.Shares.Toggle(Ann, gate);
        PlaceRow row = _world.List(Ben).Single(r => r.Sub.Contains("picked by"));
        Assert.Equal((null, "not shared any more"), (row.Km, row.Why));
    }

    [Fact]
    public void A_gate_of_ones_own_faction_is_in_every_mates_list_already()
    {
        string gate = _world.Gate(Ann, GateMark.OwnOnly);
        Assert.Null(_world.Shares.Toggle(Ann, gate));
        Assert.Null(_world.Row(Ann, gate)!.Shared);
        Assert.True(_world.Row(Ben, gate)!.Own);
    }

    [Fact]
    public void A_save_from_before_and_a_game_that_is_older_both_go_on()
    {
        PlacesFile old = PlacesFile.Read("""{"Version":1,"NextPoint":4,"Players":{"5021":{"Known":["s:Vallation Station"],"Points":[]}},"Drives":{"d":{"Goal":"s:Vallation Station","Name":"Vallation Station","By":"5021","Pick":1}}}""")!;
        Assert.Empty(old.Players[Ann].Shared);
        Assert.Empty(old.Players[Ann].Offers);
        Assert.Equal((1L, null, null), (old.NextOffer, old.Drives["d"].From, old.Drives["d"].Round));
        // A row for a game that knows nothing of sharing reads as ever; one from a server that doesn't has no such buttons.
        PlaceRow row = JsonSerializer.Deserialize<PlaceRow>("""{"Id":"p:1","Name":"Home","Sub":"set point","Km":5,"Own":true}""")!;
        Assert.Equal((null, null, null, null, null, null), (row.Shared, row.Theirs, row.Tells, row.Gives, row.Offer, row.Gps));
    }

    [Fact]
    public void What_is_sent_of_a_shared_place_never_says_where_it_is()
    {
        string home = _world.SharedPoint();
        _world.Offers.Give(Ann, Dan, home, out _);
        string sent = JsonSerializer.Serialize(_world.List(Ben).Concat(_world.List(Dan)));
        Assert.Contains("Home", sent);
        Assert.DoesNotContain("5000000", sent);
        Assert.DoesNotContain("\"At\"", sent);
        Assert.DoesNotContain(home, JsonSerializer.Serialize(_world.List(Dan)));
    }

    [Fact]
    public void The_file_doesnt_grow_with_what_others_did_with_a_place_that_is_gone()
    {
        for (int i = 0; i < 50; i++)
        {
            string id = _world.SharedPoint(Ann, $"P{i}");
            _world.Book.Star(Ben, id, shared: true);
            _world.Book.Rename(Ben, id, "Mine", shared: true);
            _world.Book.Forget(Ann, id, near: false);
        }
        _world.Shares.Tidy();
        _world.Book.Pass(60, new HashSet<string>(), 0);
        Assert.Empty(_world.File.Players);
    }
}
