using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Signatures in the list of places: how they read there, and flying to them.</summary>
public class SignatureRowsTests
{
    private const string Drive = "drive of cole";
    private readonly SignatureWorld _world = new();
    private readonly PlacesFile _file = new();
    private readonly PlaceBook _book;
    private readonly GoalBook _goals;
    private readonly SignatureWorld.Ship _anna, _cole;
    private static Vector3D Km(double x) => new(x * 1000, 9e9, 0); // (far from every planet)

    public SignatureRowsTests()
    {
        (_book, _goals) = (new PlaceBook(_file), new GoalBook(_file));
        (_anna, _cole) = (_world.Add("anna", 0), _world.Add("cole", 700));
        (_anna.At, _cole.At) = (Km(0), Km(700));
    }

    private static readonly Dictionary<string, StationPlace> NoStations = [];
    private Aims Aims => new(_goals, _book, () => NoStations, _world.Watch);
    private IReadOnlyList<PlaceRow> Rows(string player, bool antenna = true, bool fly = true, Vector3D? from = null) =>
        new PlaceRows(_book, _goals, Aims, () => NoStations, p => p, _world.Watch).For(player, Drive, from ?? _cole.At, fly, _world.Rules, [], out _, antenna);

    private KnownTrace Heard(double metres = 120)
    {
        _world.Open(_anna, 1200, metres);
        _world.Run(125);
        return _world.Watch.Book.KnownBy("cole")[0];
    }

    [Fact]
    public void A_signature_reads_with_its_size_how_far_it_is_and_how_long_it_stays()
    {
        KnownTrace known = Heard();
        PlaceRow row = Assert.Single(Rows("cole"));
        Assert.Equal(new PlaceRow(known.Trace.Id, $"{known.Trace.Code} way in, medium", "open now") { Km = 700, Heard = known.Hearing.Opening, Shows = true, Tells = true }, row);
        Assert.False(row.Own);                                                     // no star, no name of one's own
    }

    [Fact]
    public void It_is_picked_and_flown_to_like_a_point_and_one_comes_out_within_a_kilometre()
    {
        KnownTrace known = Heard();
        FoundPlace place = Aims.Find("cole", known.Trace.Id)!.Value;
        _goals.Pick(Drive, known.Trace.Id, place.Name, "cole", towards: false);
        FlightGoal goal = Aims.Of(Drive, () => true).Goal!;
        Assert.Equal(($"{known.Trace.Code} way in", (Spot)Km(0)), (goal.Name, (Spot)goal.Where.Middle));
        Assert.Equal(1000, Arrival.Within(goal.Where.Kind, _world.Rules));
        Assert.Equal(known.Trace.Id, new PlaceRows(_book, _goals, Aims, () => NoStations, p => p, _world.Watch).Goal(Drive));
    }

    [Fact]
    public void Without_an_antenna_nobody_flies_to_what_they_only_overheard()
    {
        KnownTrace known = Heard();
        _goals.Pick(Drive, known.Trace.Id, "KV-12 way in", "cole", towards: false);
        Assert.Equal((SignatureTexts.NeedsAntenna, 700.0), (Rows("cole", antenna: false)[0].Why, Rows("cole", antenna: false)[0].Km));
        Assert.Equal((null, "To fly to KV-12 way in this ship needs a working antenna."), (Aims.Of(Drive, () => false).Goal, Aims.Of(Drive, () => false).Refusal));
        Assert.NotNull(Aims.Of(Drive, () => true).Goal);
        Assert.Equal(SignatureTexts.NeedsAntenna, Assert.Single(Rows("dora", antenna: false)).Why);   // a crew mate reads the same of it
    }

    [Fact]
    public void The_ends_of_a_tunnel_one_was_in_need_no_antenna()
    {
        _world.Open(_anna, 1200);
        _world.Run(1);
        Assert.All(Rows("anna", antenna: false, from: Km(600)), r => Assert.Null(r.Why));
        Assert.Equal(2, Rows("anna", antenna: false).Count);
        _goals.Pick(Drive, _world.Watch.Book.KnownBy("anna")[0].Trace.Id, "x", "anna", towards: false);
        Assert.NotNull(Aims.Of(Drive, () => false).Goal);
    }

    [Fact]
    public void Too_far_it_can_still_be_jumped_towards()
    {
        Heard();
        PlaceRow row = Rows("cole", from: Km(3000))[0];
        Assert.Equal(("too far: 2 jumps", true), (row.Why, row.Towards));
    }

    [Fact]
    public void Another_who_is_not_to_know_of_it_sees_only_that_it_is_picked()
    {
        KnownTrace known = Heard();
        _goals.Pick(Drive, known.Trace.Id, "KV-12 way in", "cole", towards: false);
        PlaceRow row = Assert.Single(Rows("dora"));
        Assert.Equal(("KV-12 way in", "picked by cole", null), (row.Name, row.Sub, row.Heard));
        Assert.Single(Rows("cole"));
    }

    [Fact]
    public void Its_time_up_it_is_gone_from_the_list_and_nobody_flies_there()
    {
        KnownTrace known = Heard();
        _goals.Pick(Drive, known.Trace.Id, "KV-12 way in", "cole", towards: false);
        _world.Run(30 * 60);
        Assert.Contains(_world.Faded, f => f.Player == "cole" && f.Trace.Id == known.Trace.Id);
        Assert.Equal("KV-12 way in is gone. Pick another place.", Aims.Of(Drive, () => true).Refusal);
        Assert.Equal("no longer there", Assert.Single(Rows("cole")).Why);
    }

    [Fact]
    public void Forgotten_it_leaves_list_and_HUD_at_once()
    {
        _world.Open(_anna, 1200);
        _world.Run(5);
        string id = _world.Watch.Book.KnownBy("cole")[0].Trace.Id;
        Assert.True(_world.Watch.Forget("cole", id));
        Assert.Empty(Rows("cole"));
        Assert.Equal(("cole", id, 0.0), (_world.Huds[^1].Player, _world.Huds[^1].News.Id, _world.Huds[^1].News.Left));
        Assert.False(_world.Watch.Forget("cole", id));
        Assert.Equal(2, Rows("anna").Count);
    }

    [Fact]
    public void Where_the_server_sends_nothing_to_the_HUD_the_way_is_not_shown_either()
    {
        _world.Rules = new WormholeConfig { EmitSignal = false };
        Heard();
        Assert.False(Rows("cole")[0].Shows);
    }

    [Fact]
    public void At_a_station_they_are_there_to_read()
    {
        Heard();
        PlaceRow row = Rows("cole", antenna: false, fly: false)[0];
        Assert.Equal((null, 700.0, "open now"), (row.Why, row.Km, row.Sub));
        Assert.Equal(["OPEN WORMHOLES", row.Name], PlaceOrder.Lines([row], picks: false).Select(l => l.Row?.Name ?? l.Heading.ToUpperInvariant()));
    }

    [Fact]
    public void They_stand_between_what_is_in_reach_and_what_is_not_the_newest_first()
    {
        PlaceRow old = new("t:1", "KV-12 way in", "2 min left") { Km = 10, Heard = 4 }, late = new("t:2", "MR-07 way in", "29 min left") { Km = 900, Heard = 9, Why = "too far: 2 jumps" };
        PlaceRow near = new("p:1", "Near", "set point") { Km = 80, Own = true }, far = new("p:2", "Far", "set point") { Km = 8000, Own = true, Why = "too far: 5 jumps" };
        Assert.Equal(["#In reach", "Near", "#Open wormholes", "MR-07 way in", "KV-12 way in", "#Out of reach", "Far"], PlaceOrder.Lines([old, far, late, near], true).Skip(1).Select(l => l.Row?.Name ?? $"#{l.Heading}"));
    }

    [Fact]
    public void Once_its_wormhole_has_closed_it_stands_with_the_closed_ones_and_can_still_be_flown_to()
    {
        KnownTrace known = Heard();
        Assert.Null(Assert.Single(Rows("cole")).Shut);
        _world.Standing.Clear();
        _world.Run(1);
        PlaceRow row = Assert.Single(Rows("cole"));
        Assert.Equal((true, "trace fades in 28 min", null, known.Hearing.Opening), (row.Shut, row.Sub, row.Why, row.Heard));
        Assert.Equal([$"#{PlaceOrder.Closed}", row.Name], PlaceOrder.Lines([row], true).Skip(1).Select(l => l.Row?.Name ?? $"#{l.Heading}"));
        Assert.Equal([PlaceOrder.Closed, row.Name], PlaceOrder.Lines([row], picks: false).Select(l => l.Row?.Name ?? l.Heading));
    }

    [Fact]
    public void Opened_again_in_the_same_place_it_is_an_open_one_again()
    {
        Heard();
        _world.Standing.Clear();
        _world.Run(1);
        _world.Open(_anna, 1200, 120);
        _world.Run(5);
        PlaceRow row = Assert.Single(Rows("cole"));
        Assert.Equal((null, "open now"), (row.Shut, row.Sub));
    }

    [Fact]
    public void Both_ends_of_ones_own_tunnel_are_closed_with_it()
    {
        _world.Open(_anna, 1200);
        _world.Run(1);
        Assert.All(Rows("anna", from: Km(600)), r => Assert.Equal((null, "open now"), (r.Shut, r.Sub)));
        _world.Standing.Clear();
        _world.Run(1);
        IReadOnlyList<PlaceRow> rows = Rows("anna", from: Km(600));
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.True(r.Shut));
    }

    [Fact]
    public void A_gate_that_opens_again_after_a_restart_is_open_and_a_ships_wormhole_is_not()
    {
        _world.Open(_anna, 1200);
        _world.Standing.Add(900);
        _world.Watch.Gate(900, new Whose("cage", "anna", "Home"), Km(50), 50, ["anna"]);
        _world.Run(5);
        _world.Restart();
        Assert.All(Rows("anna"), r => Assert.True(r.Shut));
        _world.Standing.Add(901);
        _world.Watch.GateAgain(901, "cage", Km(50));
        _world.Run(5);
        Assert.Equal([PlaceOrder.Signatures, "Home gate, small", PlaceOrder.Closed], PlaceOrder.Lines(Rows("anna"), true).Skip(1).Take(3).Select(l => l.Row?.Name ?? l.Heading));
    }

    [Fact]
    public void Whoever_dropped_out_or_calls_for_help_is_no_open_wormhole()
    {
        _world.Faction["anna"] = _world.Faction["cole"] = "one";
        _world.Watch.DroppedOut(5, [("anna", "Anna")], Km(10), ["cole"]);
        PlaceRow row = Assert.Single(Rows("cole"));
        Assert.Equal((true, null, "Anna, dropped out here", "30 min left"), (row.Fell, row.Shut, row.Name, row.Sub));
        Assert.Equal(PlaceOrder.Fallen, PlaceOrder.Lines([row], true)[1].Heading);
    }

    [Theory]
    [InlineData(10, true, true, 2000, "Antenna: working. Stations you pass within 10 km come into this list, and so do wormholes that open within 2,000 km.")]
    [InlineData(0, true, true, 4000, "Antenna: working. Wormholes that open within 4,000 km come into this list.")]
    [InlineData(10, true, true, 0, "Antenna: working. Stations you pass within 10 km come into this list.")]
    [InlineData(10, true, false, 2000, "Antenna: none works. Nobody here finds new stations or notices wormholes.")]
    [InlineData(0, false, true, 2000, "The generator isn't running: nobody here notices wormholes.")]
    [InlineData(10, false, false, 0, "The generator isn't running: nobody here finds new stations.")]
    [InlineData(0, true, true, 0, null)]
    public void The_last_line_says_whether_anything_is_noticed(double finds, bool drive, bool antenna, double hears, string? line)
    {
        using var _ = new InEnglish();
        Assert.Equal(line, PlaceTexts.Antenna(finds, drive, antenna, hears));
    }

    private sealed class InEnglish : IDisposable
    {
        private readonly System.Globalization.CultureInfo _was = System.Globalization.CultureInfo.CurrentCulture;
        public InEnglish() => System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        public void Dispose() => System.Globalization.CultureInfo.CurrentCulture = _was;
    }
}
