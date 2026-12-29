using System.Diagnostics;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;
using static WormholeDrive.Tests.GateWorld;

namespace WormholeDrive.Tests;

/// <summary>What can happen to a gate after somebody has found it, and what must never get about.</summary>
public class GateTroubleTests
{
    private readonly GateWorld _world = new();

    [Fact]
    public void A_drive_that_settles_somewhere_else_is_a_new_gate_there_and_nobody_is_led_after_it()
    {
        string id = _world.FoundByBen(), code = _world.Row(Ben, id)!.Name;
        _world.Gates.Choose(id, GateMark.ByCode);
        PlaceRow before = _world.Row(Ben, id)!;
        _world.Sights.Lost(AnnsDrive);                       // it flies off as a ship...
        string there = _world.See(at: Outpost);              // ...and becomes a station again far away
        Assert.NotEqual(id, there);
        Assert.NotEqual(code, GateSights.Code(_world.Gates.Of(there)!));
        Assert.Equal(before, _world.Row(Ben, id));
        Assert.Null(_world.Row(Ben, there));
        Assert.Equal(("no longer there", null), (_world.Row(Ann, id, shut: true)!.Why, _world.Row(Ann, there)!.Why));
        Assert.Equal(Harbour, (Vector3D)_world.Gates.Of(id)!.At);
        _world.Sights.Knock(Ben, id);
        Assert.Equal("no answer", _world.Row(Ben, id)!.Why);
        for (int hour = 0; hour < 25; hour++)
            _world.Pass(3600);
        Assert.Null(_world.Row(Ben, id));
        Assert.Null(_world.Row(Ann, id));
        Assert.Empty(_world.Book.Known(Ben));
        Assert.NotNull(_world.Row(Ann, there));
    }

    [Fact]
    public void Its_new_place_is_found_by_whom_the_old_one_was_open_to()
    {
        string id = _world.See();
        _world.Gates.Choose(id, GateMark.OwnOnly);
        Assert.Equal(GateMark.OwnOnly, _world.Gates.Of(_world.See(at: Outpost))!.Found);
    }

    [Fact]
    public void A_drive_put_a_little_aside_is_the_same_gate()
    {
        string id = _world.FoundByBen();
        Assert.Equal(id, _world.See(at: Harbour + new Vector3D(60, 0, 0)));
        _world.Sights.Lost(AnnsDrive);
        Assert.Equal(id, _world.See());
    }

    [Fact]
    public void One_that_is_sold_is_no_longer_found_by_name_and_the_old_faction_has_it_no_more()
    {
        string id = _world.FoundByBen(GateMark.ByName);
        _world.See(owner: Dan, name: "Dans secret");
        Assert.Equal(GateMark.ByCode, _world.Gates.Of(id)!.Found);
        Assert.Equal(GateSights.Code(_world.Gates.Of(id)!), _world.Row(Ben, id)!.Name);
        Assert.Null(_world.Row(Ann, id));
        Assert.Equal("Dans secret", _world.Row(Dan, id)!.Name);
    }

    [Fact]
    public void Given_to_a_mate_it_stays_as_it_was_chosen()
    {
        string id = _world.FoundByBen(GateMark.ByName);
        _world.See(owner: Cas);
        Assert.Equal(GateMark.ByName, _world.Gates.Of(id)!.Found);
    }

    [Fact]
    public void Closed_and_then_sold_it_stays_closed()
    {
        string id = _world.FoundByBen();
        _world.Gates.Choose(id, GateMark.OwnOnly);
        _world.See(owner: Dan);
        Assert.Equal("no answer", _world.Row(Ben, id)!.Why);
    }

    [Fact]
    public void Whoever_leaves_the_faction_keeps_what_they_found_themselves_by_its_code()
    {
        string found = _world.See(), only = _world.See(FarDrive, at: Outpost, name: "Alpha");
        _world.Sights.ComesBy(Cas, found);
        _world.Faction.Remove(Cas);
        Assert.Equal(new PlaceRow(found, GateSights.Code(_world.Gates.Of(found)!), "a players' gate") { Km = 300, Own = true }, _world.Row(Cas, found));
        Assert.Null(_world.Row(Cas, only));
        _world.Faction.Add(Ben); // and whoever joins has them at once
        Assert.Equal((Base, "Alpha"), (_world.Row(Ben, found)!.Name, _world.Row(Ben, only)!.Name));
    }

    [Fact]
    public void A_station_that_is_renamed_reads_so_for_those_who_may_read_its_name()
    {
        string id = _world.FoundByBen(), code = _world.Row(Ben, id)!.Name;
        _world.See(name: "Black Harbour");
        Assert.Equal((code, "Black Harbour"), (_world.Row(Ben, id)!.Name, _world.Row(Cas, id)!.Name));
        _world.Gates.Choose(id, GateMark.ByName);
        Assert.Equal("Black Harbour", _world.Row(Ben, id)!.Name);
        _world.See(name: "  ");
        Assert.Equal((code, code), (_world.Row(Ben, id)!.Name, _world.Row(Cas, id)!.Name)); // (no name at all)
        Assert.Equal(code, _world.Row(Cas, id)!.Sub);
    }

    [Fact]
    public void Choosing_back_and_forth_never_changes_the_code()
    {
        string id = _world.FoundByBen(), code = _world.Gates.Of(id)!.Code;
        foreach (string found in new[] { GateMark.ByName, GateMark.OwnOnly, GateMark.ByCode })
            Assert.True(_world.Gates.Choose(id, found));
        Assert.Equal(code, _world.Gates.Of(id)!.Code);
        Assert.Null(_world.Row(Ben, id)!.Why);
        Assert.False(_world.Gates.Choose(id, "nobody"));
        Assert.False(_world.Gates.Choose("g:x", GateMark.ByName));
        Assert.False(_world.Gates.Choose("s:x", GateMark.ByName));
    }

    [Fact]
    public void Each_end_of_a_pair_has_its_own_code_and_its_own_owners_choice()
    {
        string here = _world.See(partner: FarDrive), far = _world.See(FarDrive, at: Outpost, name: "Dans Keep", owner: Dan, partner: AnnsDrive);
        Assert.NotEqual(_world.Gates.Of(here)!.Code, _world.Gates.Of(far)!.Code);
        _world.Gates.Choose(here, GateMark.OwnOnly);
        Assert.Equal((Discovery.Known, Discovery.New), (_world.Sights.ComesBy(Ben, here), _world.Sights.ComesBy(Ben, far)));
        Assert.DoesNotContain(" to ", _world.Row(Ben, far)!.Sub); // where it leads is nobody else's to know
    }

    [Fact]
    public void After_a_restart_everything_is_as_it_was_and_nothing_is_gone_before_it_was_looked_for()
    {
        string id = _world.FoundByBen(GateMark.ByName);
        GateMark before = _world.Gates.Of(id)!;
        _world.Restart();
        Assert.Null(_world.Row(Ann, id)!.Why);
        _world.Pass(100_000); // (no drive has been looked at yet: that isn't being gone)
        Assert.NotNull(_world.Row(Ben, id));
        Assert.Equal(id, _world.See());
        Assert.Equal((before.Code, GateMark.ByName), (_world.Gates.Of(id)!.Code, _world.Gates.Of(id)!.Found));
        Assert.Equal(Base, _world.Row(Ben, id)!.Name);
    }

    [Fact]
    public void A_drive_that_never_opened_a_gate_leaves_nothing_behind()
    {
        _world.See(state: GateState.Shut);
        _world.Sights.Lost(AnnsDrive);
        _world.Pass(700);
        Assert.Empty(_world.File.Gates);
        Assert.Null(_world.Gates.IdOf(AnnsDrive));
    }

    [Fact]
    public void A_gate_blown_up_while_somebody_flies_there_changes_nothing_for_them()
    {
        string id = _world.FoundByBen();
        _world.Goals.Pick(Ship, id, _world.Aims.Openly(Ben, id, ""), Ben, false);
        FlightGoal flown = _world.Aims.Of(Ship).Goal!;
        _world.Sights.Lost(AnnsDrive);
        Assert.Equal(Harbour + new Vector3D(0, 40, 0), flown.Where.Middle);
        _world.Goals.Arrived(Ship, flown.Pick, leg: false);
        Assert.Null(_world.Goals.Picked(Ship));
    }

    /// <summary>All that is ever sent to somebody about a gate that they may only know by its code, or not at all.</summary>
    [Theory]
    [InlineData(GateMark.ByCode)]
    [InlineData(GateMark.OwnOnly)]
    public void Nothing_that_is_sent_to_a_stranger_names_the_station_its_owner_or_its_drive(string found)
    {
        var sent = new List<string>();
        foreach (GateState state in new[] { GateState.Open, GateState.Shut, GateState.Down })
            foreach (string picker in new[] { Ann, Ben })
            {
                var world = new GateWorld();
                string id = world.FoundByBen(), code = world.Gates.Of(id)!.Code;
                world.See(FarDrive, at: Outpost, name: "Alpha Station", partner: AnnsDrive);
                world.See(state: state, zone: 3000, partner: FarDrive);
                world.Gates.Choose(id, found);
                world.Goals.Pick(Ship, id, world.Aims.Openly(picker, id, Base), picker, false);
                foreach (string stranger in new[] { Ben, Dan })
                {
                    IReadOnlyList<PlaceRow> rows = world.Rows.For(stranger, Ship, Away, true, Settings, [], out _);
                    var head = new PlacesHead(world.Sights.GoalFor(stranger, world.Rows.Goal(Ship)));
                    var has = new RowChanges(1, Ship);
                    sent.Add(new News { Places = has.Whole(head, rows) }.ToJson());
                    Assert.Contains(rows, r => r.Id == head.Goal); // (they see that something is set)
                    if (found == GateMark.OwnOnly && stranger == Dan) // who never found it reads not even its code or how far it is
                    {
                        Assert.DoesNotContain(code, sent[^1]);
                        Assert.DoesNotContain(id, sent[^1]);
                        Assert.All(rows, r => Assert.Null(r.Km));
                    }
                }
                Aim aim = world.Aims.Of(Ship);
                sent.Add($"{aim.Goal?.Name} {aim.Refusal}"); // the panel's line, and what is said aboard
                sent.Add(System.Text.Json.JsonSerializer.Serialize(world.Rows.Goal(Ship)));
            }
        foreach (string secret in new[] { Base, "Red", "Alpha", AnnsDrive, FarDrive, Ann + "\"", "shut", "down", "guarded", "no longer", "\"At\"" })
            Assert.All(sent, s => Assert.DoesNotContain(secret, s));
    }

    [Fact]
    public void Hundreds_of_gates_take_no_time_and_every_one_has_a_code_of_its_own()
    {
        _world.Gates.OtherCodes = () => ["KV-12"];
        for (int i = 0; i < 700; i++)
            _world.See($"drive{i}", at: Harbour + new Vector3D(20_000.0 * i, 0, 0), name: $"Base {i}", owner: i % 7 == 0 ? Ann : Dan);
        Assert.Equal(700, _world.Gates.Codes.Append("KV-12").Distinct().Count() - 1);
        var clock = Stopwatch.StartNew();
        foreach (string id in _world.Gates.All.Select(g => g.Id).ToList())
            _world.Sights.ComesBy(Ben, id);
        IReadOnlyList<PlaceRow> rows = _world.Rows.For(Ben, Ship, Away, true, Settings, [], out int more);
        Assert.Equal((500, 0), (rows.Count, more)); // (the oldest go, as with stations)
        Assert.Equal(100, _world.Rows.For(Ann, Ship, Away, true, Settings, [], out _).Count);
        for (int i = 0; i < 700; i++)
            _world.Sights.Near(Harbour, 1e4).ToList();
        _world.Pass(60);
        Assert.InRange(clock.ElapsedMilliseconds, 0, 1500);
        Assert.InRange(new News { Places = new RowChanges(1, Ship).Whole(new PlacesHead((string?)null), rows) }.ToJson().Length, 0, 100_000);
    }

    [Fact]
    public void Hundreds_of_closed_gates_and_a_full_server_dont_hold_it_up_every_minute()
    {
        List<string> open = [], closed = [];
        for (int i = 0; i < 600; i++)
            (i % 2 == 0 ? open : closed).Add(_world.See($"drive{i}", at: Harbour + new Vector3D(20_000.0 * i, 0, 0)));
        for (int player = 0; player < 100; player++)
            foreach (string id in open.Append(closed[0]))
                _world.Sights.ComesBy($"9{player}", id);
        _world.Sights.ComesBy(Cas, closed[0]);
        foreach (string id in closed)
            _world.Gates.Choose(id, GateMark.OwnOnly);
        for (int hour = 0; hour < 25; hour++)
            _world.Pass(3600);
        Assert.Equal(open, _world.Book.Known("950"));
        Assert.Equal([closed[0]], _world.Book.Known(Cas));
        double best = double.MaxValue; // (it took 40 ms when each gate was looked for in every list, and takes 1.6)
        for (int again = 0; again < 5; again++)
        {
            var clock = Stopwatch.StartNew();
            _world.Sights.Pass(60);
            best = Math.Min(best, clock.Elapsed.TotalMilliseconds);
        }
        Assert.InRange(best, 0, 15);
    }

    [Fact]
    public void Gates_in_a_file_somebody_had_their_hands_in_cost_themselves_only()
    {
        var world = new GateWorld("""
            {"Gates":{"a":{"Drive":"d1","Code":"RT-41","Found":"nobody","At":{"X":1,"Y":2,"Z":3},"Middle":{"X":1,"Y":2,"Z":3},"GoneFor":-5,"Later":7},
            "b":{"Drive":"d1","Code":"RT-41","At":{"X":1,"Y":2,"Z":3},"Middle":{"X":1,"Y":2,"Z":3}},"c":null,"d":{"At":{"X":1e300,"Y":0,"Z":0}},"e":{"Name":null,"Code":null,"Owner":null,"Drive":null}}}
            """);
        Assert.Equal(["g:a", "g:b", "g:e"], world.Gates.All.Select(g => g.Id));
        Assert.Equal(("RT-41", GateMark.ByCode, 0.0), (world.Gates.Of("g:a")!.Code, world.Gates.Of("g:a")!.Found, world.Gates.Of("g:a")!.GoneFor));
        Assert.Equal(3, world.Gates.Codes.Distinct().Count());
        Assert.Equal("g:a", world.Gates.IdOf("d1"));
        Assert.Contains("\"Later\": 7", world.File.Write()); // (what a newer version put in stays)
    }

    [Fact]
    public void A_save_from_before_there_were_gates_begins_with_none()
    {
        var world = new GateWorld("""{"Version":1,"Players":{"5021":{"Known":["s:Vallation Station"],"Met":["s:Vallation Station"]}}}""");
        Assert.Empty(world.Gates.All);
        Assert.NotNull(world.Row(Ann, world.See()));
        Assert.Contains("s:Vallation Station", world.Book.Known(Ann));
    }

    [Fact]
    public void A_drive_built_again_at_a_hidden_base_is_hidden_too()
    {
        _world.Gates.Choose(_world.See(), GateMark.OwnOnly);
        _world.Sights.Lost(AnnsDrive); // blown up; the new one is another block
        string again = _world.See("new", at: Harbour + new Vector3D(30, 0, 0), owner: Cas), other = _world.See("dans", at: Harbour + new Vector3D(300, 0, 0), owner: Dan), far = _world.See("far", at: Outpost);
        Assert.Equal((GateMark.OwnOnly, GateMark.ByCode, GateMark.ByCode), (_world.Gates.Of(again)!.Found, _world.Gates.Of(other)!.Found, _world.Gates.Of(far)!.Found));
        Assert.Equal(Discovery.Known, _world.Sights.ComesBy(Ben, again));
    }

    [Fact]
    public void Closed_after_a_mate_has_picked_it_its_name_is_told_no_more()
    {
        string id = _world.FoundByBen(GateMark.ByName);
        _world.Goals.Pick(Ship, id, _world.Aims.Openly(Ann, id, Base), Ann, false);
        Assert.Equal(Base, _world.Aims.Of(Ship).Goal!.Name);
        _world.Gates.Choose(id, GateMark.OwnOnly);
        _world.See(state: GateState.Shut);
        Assert.Equal("A players' gate does not answer. Nothing was used.", _world.Aims.Of(Ship).Refusal);
    }

    [Fact]
    public void Sold_while_it_is_picked_it_is_gone_for_the_old_owner_and_never_a_jump_straight_ahead()
    {
        string id = _world.See();
        _world.Goals.Pick(Ship, id, _world.Aims.Openly(Ann, id, Base), Ann, false);
        _world.See(owner: Dan);
        Aim aim = _world.Aims.Of(Ship);
        Assert.Null(aim.Goal);
        Assert.Matches("^Gate .* is gone. Pick another place.$", aim.Refusal);
    }

    [Fact]
    public void A_wormhole_never_goes_by_the_code_of_a_gate()
    {
        var signatures = new SignatureBook(_world.File.Signatures) { OtherCodes = () => _world.Gates.Codes };
        _world.Gates.OtherCodes = () => signatures.Codes;
        for (int i = 0; i < 300; i++)
        {
            Assert.DoesNotContain(signatures.NewCode(), _world.Gates.Codes);
            _world.See($"drive{i}", at: Harbour + new Vector3D(20_000.0 * i, 0, 0));
        }
        Assert.Equal(300, _world.Gates.Codes.Distinct().Count());
    }
}
