using WormholeDrive.Rules;
using Xunit;
using static WormholeDrive.Tests.GateWorld;

namespace WormholeDrive.Tests;

public class GateSightsTests
{
    private readonly GateWorld _world = new();

    [Fact]
    public void Whoever_comes_by_finds_a_gate_by_its_code()
    {
        string id = _world.See();
        Assert.Null(_world.Row(Ben, id));
        Assert.Equal(Discovery.New, _world.Sights.ComesBy(Ben, id));
        Assert.Equal(Discovery.Known, _world.Sights.ComesBy(Ben, id));
        PlaceRow row = _world.Row(Ben, id)!;
        Assert.Matches("^Gate [A-Z]{2}-[0-9]{2}$", row.Name);
        Assert.Equal(new PlaceRow(id, row.Name, "a players' gate") { Km = 300, Own = true }, row);
    }

    [Fact]
    public void By_name_everybody_reads_the_stations_name()
    {
        string id = _world.FoundByBen(GateMark.ByName);
        Assert.Equal((Base, "a players' gate"), (_world.Row(Ben, id)!.Name, _world.Row(Ben, id)!.Sub));
    }

    [Fact]
    public void Only_for_the_faction_nobody_else_finds_it()
    {
        string id = _world.See();
        _world.Gates.Choose(id, GateMark.OwnOnly);
        Assert.Equal(Discovery.Known, _world.Sights.ComesBy(Ben, id));
        Assert.Empty(_world.Rows.For(Ben, Ship, Away, true, Settings, [], out _));
    }

    [Theory]
    [InlineData(GateState.Shut)]
    [InlineData(GateState.Down)]
    public void A_gate_that_is_not_open_is_found_by_no_stranger(GateState state)
    {
        string id = _world.See();
        _world.See(state: state);
        Assert.Equal(Discovery.Known, _world.Sights.ComesBy(Ben, id));
        Assert.Null(_world.Row(Ben, id));
    }

    [Fact]
    public void The_owner_and_the_faction_have_theirs_without_finding_them_and_see_how_they_are()
    {
        string id = _world.See(partner: FarDrive), far = _world.See(FarDrive, at: Outpost, name: "Alpha Station", partner: AnnsDrive);
        string code = GateSights.Code(_world.Gates.Of(id)!);
        foreach (string friend in new[] { Ann, Cas })
        {
            Assert.Equal(new PlaceRow(id, Base, $"{code} to Alpha") { Km = 300, Own = true, Open = true }, _world.Row(friend, id));
            Assert.NotNull(_world.Row(friend, far));
        }
        _world.See(state: GateState.Shut);
        Assert.Equal("its gate is shut", _world.Row(Cas, id, shut: true)!.Why);
        _world.See(state: GateState.Down);
        Assert.Equal("its gate is down, it opens again soon", _world.Row(Cas, id, shut: true)!.Why);
        _world.Sights.Lost(AnnsDrive);
        Assert.Equal("no longer there", _world.Row(Cas, id, shut: true)!.Why);
    }

    [Fact]
    public void A_drive_that_never_held_a_gate_is_in_nobodys_list()
    {
        string id = _world.See(state: GateState.Shut);
        Assert.Null(_world.Row(Ann, id));
        Assert.Empty(_world.Sights.Near(Harbour, 1e4));
    }

    [Fact]
    public void Where_it_leads_is_told_only_as_far_as_one_may_know_the_other_end()
    {
        string id = _world.See(partner: FarDrive), code = GateSights.Code(_world.Gates.Of(id)!);
        string far = _world.See(FarDrive, at: Outpost, name: "Dans Keep", owner: Dan, partner: AnnsDrive);
        Assert.Equal($"{code} to another station", _world.Row(Ann, id)!.Sub);
        _world.Sights.ComesBy(Ann, far);
        Assert.Equal($"{code} to {GateSights.Code(_world.Gates.Of(far)!)}", _world.Row(Ann, id)!.Sub);
        _world.Gates.Choose(far, GateMark.OwnOnly);
        Assert.Equal($"{code} to another station", _world.Row(Ann, id)!.Sub);
        _world.Gates.Choose(far, GateMark.ByName);
        Assert.Equal($"{code} to Dans Keep", _world.Row(Ann, id)!.Sub);
    }

    [Theory]
    [InlineData(GateState.Shut)]
    [InlineData(GateState.Down)]
    public void A_stranger_never_reads_how_it_is_only_that_it_does_not_answer_once_they_have_asked(GateState state)
    {
        string id = _world.FoundByBen();
        PlaceRow before = _world.Row(Ben, id)!;
        _world.See(state: state, zone: 5000);
        Assert.Equal(before, _world.Row(Ben, id)); // (nothing gives away that something has happened, nor that it is guarded now)
        _world.Goals.Pick(Ship, id, _world.Aims.Openly(Ben, id, "x"), Ben, false);
        Assert.NotNull(_world.Aims.Of(Ship).Goal);

        _world.Sights.Knock(Ben, id);
        Assert.Equal($"{before.Name} does not answer. Nothing was used.", _world.Aims.Of(Ship).Refusal);
        Assert.Equal(before with { Why = "no answer" }, _world.Row(Ben, id));

        _world.See();
        Assert.Equal("no answer", _world.Row(Ben, id)!.Why); // (until it is asked again)
        _world.Sights.Knock(Ben, id);
        Assert.Equal(before, _world.Row(Ben, id));
        Assert.NotNull(_world.Aims.Of(Ship).Goal);
    }

    [Fact]
    public void Coming_by_shows_too_whether_it_answers()
    {
        string id = _world.FoundByBen();
        _world.Sights.Lost(AnnsDrive);
        Assert.Contains(id, _world.Sights.Near(Harbour, 1e4)); // (the place is remembered)
        Assert.Equal(Discovery.Again, _world.Sights.ComesBy(Ben, id));
        Assert.Equal(Discovery.Known, _world.Sights.ComesBy(Ben, id));
        Assert.Equal("no answer", _world.Row(Ben, id)!.Why);
        _world.See();
        Assert.Equal(Discovery.Again, _world.Sights.ComesBy(Ben, id));
        Assert.Null(_world.Row(Ben, id)!.Why);
    }

    [Fact]
    public void One_that_did_not_answer_can_be_asked_again_after_a_while()
    {
        string id = _world.FoundByBen();
        _world.Sights.Lost(AnnsDrive);
        _world.Sights.Knock(Ben, id);
        _world.Now += 590;
        Assert.Equal("no answer", _world.Row(Ben, id)!.Why);
        _world.Now += 20;
        Assert.Null(_world.Row(Ben, id)!.Why);
    }

    [Fact]
    public void Closed_later_it_does_not_answer_strangers_and_goes_after_a_day()
    {
        string id = _world.FoundByBen();
        PlaceRow before = _world.Row(Ben, id)!;
        _world.Book.Star(Ben, id);
        _world.Goals.Pick(Ship, id, before.Name, Ben, false);
        _world.Gates.Choose(id, GateMark.OwnOnly);
        Assert.Equal(before with { Star = true, Why = "no answer" }, _world.Row(Ben, id));
        Assert.Equal($"{before.Name} does not answer. Nothing was used.", _world.Aims.Of(Ship).Refusal); // the same words as ever
        _world.Pass(86_000);
        Assert.NotNull(_world.Row(Ben, id));
        _world.Pass(1000);
        Assert.Null(_world.Row(Ben, id));
        Assert.False(_world.Book.Starred(Ben, id));
        Assert.NotNull(_world.Row(Ann, id));
        Assert.NotNull(_world.Row(Cas, id));
    }

    [Fact]
    public void A_star_and_a_name_work_for_gates_as_for_any_place()
    {
        string id = _world.FoundByBen(), code = _world.Row(Ben, id)!.Name;
        _world.Book.Rename(Ben, id, "Red's shop");
        _world.Book.Star(Ben, id);
        PlaceRow row = _world.Row(Ben, id)!;
        Assert.Equal(("Red's shop", $"{code}, a players' gate", true), (row.Name, row.Sub, row.Star));
        Assert.True(_world.Book.Rename(Ann, id, "Home") && _world.Book.Star(Ann, id));
        Assert.Equal(("Home", $"{Base}, {code}"), (_world.Row(Ann, id)!.Name, _world.Row(Ann, id)!.Sub));
    }

    [Fact]
    public void Ones_own_gate_can_be_forgotten_and_is_found_again_after_leaving()
    {
        string id = _world.See();
        Assert.True(_world.Book.Forget(Ann, id, near: true));
        Assert.Null(_world.Row(Ann, id));
        Assert.NotNull(_world.Row(Cas, id));
        Assert.Equal(Discovery.Known, _world.Sights.ComesBy(Ann, id)); // still beside it
        _world.Restart();
        _world.See();
        Assert.Null(_world.Row(Ann, id));
        _world.Book.Away(Ann, id);
        Assert.Equal(Discovery.Again, _world.Sights.ComesBy(Ann, id)); // no news: they knew it
        Assert.NotNull(_world.Row(Ann, id));
    }

    [Fact]
    public void Who_uses_a_drive_that_somebody_else_has_set_to_a_gate_reads_what_everybody_may()
    {
        string id = _world.See(), code = GateSights.Code(_world.Gates.Of(id)!);
        _world.Goals.Pick(Ship, id, _world.Aims.Openly(Ann, id, Base), Ann, false);
        Assert.Equal(new PlaceRow(id, code, "picked by Ann") { Km = 300 }, _world.Row(Ben, id));
        Assert.Equal(code, _world.Aims.Of(Ship).Goal!.Name); // the panel's line is read by all
        _world.See(state: GateState.Shut);
        Assert.Equal("no answer", _world.Row(Ben, id)!.Why);
        Assert.Equal("its gate is shut", _world.Row(Ann, id)!.Why);

        _world.See();
        _world.Gates.Choose(id, GateMark.OwnOnly);
        Assert.Null(_world.Row(Ben, id));
        Assert.Equal(new PlaceRow(GateSights.Hidden, "A players' gate", "picked by Ann"), _world.Row(Ben, GateSights.Hidden));
        Assert.Equal(GateSights.Hidden, _world.Sights.GoalFor(Ben, _world.Rows.Goal(Ship)));
        Assert.Equal(id, _world.Sights.GoalFor(Cas, _world.Rows.Goal(Ship)));
        Assert.Equal("a players' gate", _world.Aims.Of(Ship).Goal!.Name);
        Assert.NotNull(_world.Row(Cas, id));
    }

    [Fact]
    public void The_owner_reads_what_others_would_see_and_the_choice_goes_over_the_network_whole()
    {
        var finds = new GateFinds(GateMark.ByCode, Base, "Gate RT-41");
        Assert.Equal(["everyone, by name: others see \"Red Harbour Market\"", "everyone, by a code: others see \"Gate RT-41\"", "only my faction: others don't find it"], finds.Rows().Select(r => $"{r.Name}: {r.Sub}"));
        Assert.All(finds.Rows(), r => Assert.True(GateMark.IsChoice(r.Id)));
        var head = new PlacesHead((string?)null) { Finds = finds };
        string json = new News { Places = new RowChanges(1, Ship).Whole(head, []) }.ToJson();
        Assert.Equal(head, News.Parse(json)!.Places!.Head);
        Assert.DoesNotContain("everyone", json);
        var has = new RowChanges(2, Ship);
        has.Whole(head, []);
        Assert.Equal(GateMark.ByName, has.Next(head with { Finds = finds with { Choice = GateMark.ByName } }, [])!.Head!.Finds!.Choice);
    }

    [Fact]
    public void For_testing_a_list_is_written_in_one_line_and_emptied()
    {
        string id = _world.FoundByBen();
        _world.Book.Rename(Ben, id, "Red's shop");
        Assert.Equal("nothing", _world.Book.Written(Dan));
        Assert.Contains($"\"{id}\":\"Red's shop\"", _world.Book.Written(Ben));
        Assert.DoesNotContain('\n', _world.Book.Written(Ben));
        _world.Book.Clear(Ben);
        _world.Book.Clear(Ann);
        Assert.Null(_world.Row(Ben, id));
        Assert.Equal(Discovery.New, _world.Sights.ComesBy(Ben, id)); // (as if they had never been there)
        Assert.NotNull(_world.Row(Ann, id));
    }
}
