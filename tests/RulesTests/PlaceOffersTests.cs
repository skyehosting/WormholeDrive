using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;
using static WormholeDrive.Tests.ShareWorld;

namespace WormholeDrive.Tests;

/// <summary>A place passed on from one player to another.</summary>
public class PlaceOffersTests
{
    private readonly ShareWorld _world = new();

    private WormholeDrive.Rules.Offered Give(string from, string to, string id) => _world.Offers.Give(from, to, id, out _);
    private PlaceRow? Offered(string player) => _world.List(player).FirstOrDefault(r => r.Offer == true);
    private Taken Take(string player, int most = 20) => _world.Offers.Take(player, Offered(player)?.Id ?? "", most, out _);

    [Fact]
    public void A_point_taken_is_the_others_own_from_then_on()
    {
        string home = _world.Point();
        Assert.True(_world.Row(Ann, home)!.Gives);
        Assert.Equal(WormholeDrive.Rules.Offered.Yes, _world.Offers.Give(Ann, Dan, home, out bool fresh)); // of another faction
        Assert.True(fresh);
        PlaceRow row = Offered(Dan)!;
        Assert.Equal(("Home", "from Ann: set point", "take it to fly there", false), (row.Name, row.Sub, row.Why, row.Own));
        Assert.Null(_world.Aims.Find(Dan, row.Id));     // no way to it, nor a flight, before it is taken
        Assert.Null(_world.Aims.Find(Dan, home));
        Assert.Equal(Taken.Yes, Take(Dan));
        SetPoint own = Assert.Single(_world.Book.Points(Dan));
        Assert.Equal((_world.Book.PointOf(Ann, home)!.At, "Home"), (own.At, own.Name));
        Assert.NotEqual(home, own.Id);
        _world.Book.Forget(Ann, home, near: false);
        Assert.NotNull(_world.Aims.Find(Dan, own.Id));  // Ann deletes hers, Dan keeps his
        Assert.Null(Offered(Dan));
    }

    [Fact]
    public void Taking_it_twice_or_somebody_elses_does_nothing()
    {
        Give(Ann, Dan, _world.Point());
        string offer = Offered(Dan)!.Id;
        Assert.Equal(Taken.No, _world.Offers.Take(Eve, offer, 20, out _));
        Assert.Equal(Taken.Yes, _world.Offers.Take(Dan, offer, 20, out _));
        Assert.Equal(Taken.No, _world.Offers.Take(Dan, offer, 20, out _));
        Assert.Single(_world.Book.Points(Dan));
    }

    [Fact]
    public void Whoever_has_as_many_points_as_they_may_keeps_the_offer()
    {
        _world.Point(Dan, "Own");
        Give(Ann, Dan, _world.Point());
        Assert.Equal(Taken.Full, Take(Dan, most: 1));
        Assert.NotNull(Offered(Dan));
        Assert.Equal(Taken.Yes, Take(Dan, most: 2));
    }

    [Fact]
    public void A_station_comes_into_the_list_by_its_own_name()
    {
        _world.Book.Discover(Ann, Vallation);
        _world.Book.Rename(Ann, Vallation, "Where the loot is");
        Give(Ann, Dan, Vallation);
        Assert.Equal("Vallation Station", Offered(Dan)!.Name);
        Take(Dan);
        Assert.True(_world.Row(Dan, Vallation)!.Own);
    }

    [Fact]
    public void A_station_forgotten_while_beside_it_can_be_taken_there_and_then()
    {
        _world.Book.Discover(Ann, Vallation);
        _world.Book.Discover(Dan, Vallation);
        _world.Book.Forget(Dan, Vallation, near: true);
        Give(Ann, Dan, Vallation);
        Assert.Equal(Taken.Yes, Take(Dan));
        Assert.True(_world.Row(Dan, Vallation)!.Own);
    }

    [Fact]
    public void That_somebody_knows_a_station_already_is_not_told_to_whoever_offers_it()
    {
        _world.Book.Discover(Ann, Vallation);
        _world.Book.Discover(Dan, Vallation);
        Assert.Equal(WormholeDrive.Rules.Offered.Yes, _world.Offers.Give(Ann, Dan, Vallation, out bool fresh));
        Assert.False(fresh);
        Assert.Null(Offered(Dan));
    }

    [Fact]
    public void No_two_offers_go_by_one_number_whatever_the_file_says()
    {
        Give(Ann, Dan, _world.Point());
        _world.File.NextOffer = 1;                      // somebody had their hands in it
        _world.Restart();
        Give(Ben, Dan, _world.Point(Ben, "Mine"));
        Assert.Equal(2, _world.List(Dan).Where(r => r.Offer == true).Select(r => r.Id).Distinct().Count());
    }

    [Fact]
    public void The_same_place_offered_again_is_the_same_offer()
    {
        string home = _world.Point();
        Give(Ann, Dan, home);
        Assert.Equal(WormholeDrive.Rules.Offered.Yes, _world.Offers.Give(Ann, Dan, home, out bool fresh));
        Assert.False(fresh);                            // no second word about it on their screen
        Assert.Single(_world.List(Dan), r => r.Offer == true);
    }

    [Fact]
    public void Nobody_can_be_flooded()
    {
        int fresh = 0;
        for (int i = 0; i < 200; i++)
        {
            _world.Offers.Give(Ann, Dan, _world.Point(Ann, $"P{i}"), out bool told);
            fresh += told ? 1 : 0;
        }
        Assert.Equal(3, fresh);
        Assert.Equal(WormholeDrive.Rules.Offered.Many, Give(Ann, Dan, _world.Point()));
        // Taking them all makes no room for more at once: so many in ten minutes, and that is that.
        for (int round = 0; round < 10; round++)
        {
            while (Offered(Dan) != null)
                Take(Dan);
            _world.Offers.Give(Ann, Dan, _world.Point(), out bool told);
            fresh += told ? 1 : 0;
        }
        Assert.Equal(5, fresh);
        _world.Pass(601);
        Assert.Equal(WormholeDrive.Rules.Offered.Yes, Give(Ann, Dan, _world.Point()));
    }

    [Fact]
    public void Many_who_offer_at_once_fill_no_list_either()
    {
        foreach (int giver in Enumerable.Range(900, 50))
            Give(giver.ToString(), Dan, _world.Point(giver.ToString()));
        Assert.Equal(10, _world.List(Dan).Count(r => r.Offer == true));
    }

    [Fact]
    public void Whoever_is_refused_has_to_leave_them_alone_for_an_hour()
    {
        Give(Ann, Dan, _world.Point());
        Give(Ann, Dan, _world.Point(Ann, "Other"));
        Assert.NotNull(_world.Offers.Refuse(Dan, Offered(Dan)!.Id));
        Assert.Null(Offered(Dan));                      // all of hers
        Assert.Equal(WormholeDrive.Rules.Offered.Refused, Give(Ann, Dan, _world.Point()));
        Assert.Equal(WormholeDrive.Rules.Offered.Yes, Give(Ben, Dan, _world.Point(Ben)));
        Assert.Equal(WormholeDrive.Rules.Offered.Yes, Give(Ann, Eve, _world.Point()));
        _world.Pass(3601);
        Assert.Equal(WormholeDrive.Rules.Offered.Yes, Give(Ann, Dan, _world.Point()));
        Assert.Null(_world.Offers.Refuse(Eve, "o:999"));
    }

    [Fact]
    public void What_is_only_shared_or_not_known_or_ones_own_cant_be_passed_on()
    {
        string home = _world.SharedPoint();
        Assert.Null(_world.Row(Ben, home)!.Gives);
        Assert.Equal(WormholeDrive.Rules.Offered.No, Give(Ben, Dan, home));
        Assert.Equal(WormholeDrive.Rules.Offered.No, Give(Ann, Dan, "p:999"));
        Assert.Equal(WormholeDrive.Rules.Offered.No, Give(Ann, Ann, home));
        Assert.Equal(WormholeDrive.Rules.Offered.No, Give(Ann, Dan, PlaceBook.Back));
        Assert.Equal(WormholeDrive.Rules.Offered.No, Give(Ann, Dan, "t:1"));
    }

    [Fact]
    public void A_place_that_is_gone_has_no_button_to_give_it()
    {
        _world.Book.Discover(Ann, Vallation);
        Assert.True(_world.Row(Ann, Vallation)!.Gives);
        _world.Stations.Remove(Vallation);
        Assert.Equal(("no longer there", null), (_world.Row(Ann, Vallation)!.Why, _world.Row(Ann, Vallation)!.Gives));
    }

    [Fact]
    public void A_gate_goes_only_to_whom_its_owner_lets_find_it()
    {
        string gate = _world.Gate(Dan, GateMark.OwnOnly);
        Assert.Equal(WormholeDrive.Rules.Offered.NotTheirs, Give(Dan, Ann, gate));
        Assert.Null(Offered(Ann));
        _world.Gates.Choose(gate, GateMark.ByCode);
        Assert.Equal(WormholeDrive.Rules.Offered.Yes, Give(Dan, Ann, gate));
        Assert.DoesNotContain("Den", Offered(Ann)!.Name);
        // Closed before it is taken: it can't be, and the list doesn't say why.
        string offer = Offered(Ann)!.Id;
        _world.Gates.Choose(gate, GateMark.OwnOnly);
        Assert.Null(Offered(Ann));
        Assert.Equal(Taken.No, _world.Offers.Take(Ann, offer, 20, out _));
        _world.Pass(60);
        Assert.Empty(_world.File.Players[Ann].Offers);
        // And whoever took it while they might, is shut out like everybody else.
        _world.Gates.Choose(gate, GateMark.ByCode);
        Give(Dan, Ann, gate);
        Take(Ann);
        Assert.NotEqual("no answer", _world.Row(Ann, gate)!.Why);
        _world.Gates.Choose(gate, GateMark.OwnOnly);
        Assert.Equal("no answer", _world.Row(Ann, gate)!.Why);
        Assert.Equal(WormholeDrive.Rules.Offered.No, Give(Ann, Eve, gate));
    }

    [Fact]
    public void Offers_outlast_a_restart_and_the_ones_time_and_a_lost_station_take_away_go()
    {
        _world.Book.Discover(Ann, Vallation);
        Give(Ann, Dan, Vallation);
        Give(Ann, Dan, _world.Point());
        _world.Restart();
        Assert.Equal(2, _world.List(Dan).Count(r => r.Offer == true));
        _world.Stations.Remove(Vallation);
        _world.Pass(60);
        Assert.Equal("Home", Assert.Single(_world.File.Players[Dan].Offers).Name);
        _world.Book.Pass(60, new HashSet<string>(), 0);
        Assert.NotNull(Offered(Dan));                   // (somebody who has nothing else is kept with it)
        _world.Pass(86_400);
        Assert.Empty(_world.File.Players[Dan].Offers);
        _world.Restart();
        Give(Ann, Dan, _world.Point());
        Assert.Equal("o:3", Offered(Dan)!.Id);          // and no number twice
    }

    [Fact]
    public void A_server_that_doesnt_want_it_shows_none_and_lets_nobody_offer()
    {
        string home = _world.Point();
        Give(Ann, Dan, home);
        _world.Rules = new WormholeConfig { SharePlaces = false };
        Assert.Null(Offered(Dan));
        Assert.Null(_world.Row(Ann, home)!.Gives);
        Assert.Equal(WormholeDrive.Rules.Offered.No, Give(Ann, Dan, home));
    }

    [Fact]
    public void Offers_stand_under_a_heading_of_their_own_before_the_favourites()
    {
        Give(Ann, Dan, _world.Point());
        _world.Book.Star(Dan, _world.Point(Dan, "Own"));
        Assert.Equal(["Blind", PlaceOrder.Offers, "Home", PlaceOrder.Favourites, "Own"],
            PlaceOrder.Lines(_world.List(Dan), true).Select(l => l.Row?.Name ?? l.Heading));
    }

    [Theory]
    [InlineData("Ben", "Ben")]
    [InlineData("ben", "Ben")]
    [InlineData(" ann", "Anna-Lena")]
    [InlineData("lena", "Anna-Lena")]
    [InlineData("be", null)]
    [InlineData("zoe", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void A_player_is_found_by_as_much_of_their_name_as_it_takes(string? typed, string? found) =>
        Assert.Equal(found, WhoIsMeant.Find(typed, ["Ben", "Benny", "Anna-Lena"], n => n, out _));

    [Fact]
    public void Two_of_one_name_are_nobody_to_be_sure_of()
    {
        Assert.Null(WhoIsMeant.Find("Ben", [new string("Ben"), new string("Ben"), "Cas"], n => n, out IReadOnlyList<string> several));
        Assert.Equal("2 players in the game are called Ben, so it can't be told which one you mean.", ShareTexts.Several(several));
        Assert.Equal("Which one? Ben, Benny.", ShareTexts.Several(["Ben", "Benny"]));
        Assert.Equal(2, several.Count);
        Assert.Equal("Nobody called Zoe is in the game. There are: Ben, Cas.", ShareTexts.Nobody("Zoe", ["Ben", "Cas"]));
        Assert.EndsWith("8 more.", ShareTexts.Nobody("", Enumerable.Range(1, 16).Select(i => $"P{i}").ToList()));
    }
}
