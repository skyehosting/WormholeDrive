using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>A signature somebody overheard, told to their faction.</summary>
public class TellMatesTests
{
    private readonly SignatureWorld _world = new();
    private readonly SignatureWorld.Ship _thief;
    private string Trace => _world.Watch.Book.KnownBy("Ann").First().Trace.Id;

    public TellMatesTests()
    {
        _thief = _world.Add("Thief", 0);
        _world.Add("Ann", 300);
        foreach (string mate in new[] { "Ann", "Ben", "Cas" })
            _world.Faction[mate] = "Red";
        _world.Here.Add("Ben");       // in the game, with no ship at all
        _world.Here.Add("Stranger");
    }

    private void Overhear(double seconds = 1)
    {
        _world.Open(_thief, 900);
        _world.Run(seconds);
    }

    [Fact]
    public void Mates_who_are_in_the_game_learn_it_for_the_time_that_is_left_and_nobody_else_does()
    {
        Overhear(600);
        Assert.Equal(["Ben"], _world.Watch.TellMates("Ann", Trace, _world.Here)!.Select(t => t.Player));
        Hearing ann = _world.Watch.Book.Known("Ann", Trace)!.Value.Hearing, ben = _world.Watch.Book.Known("Ben", Trace)!.Value.Hearing;
        Assert.Equal((ann.Left, ann.At, ann.Hud, "Ann"), (ben.Left, ben.At, ben.Hud, ben.From));
        Assert.Null(_world.Watch.Book.Known("Cas", Trace));        // away: hears nothing later either
        Assert.Null(_world.Watch.Book.Known("Stranger", Trace));
        _world.Run(1300);
        Assert.Empty(_world.List("Ben"));                          // and it fades for both at once
        Assert.Empty(_world.List("Ann"));
    }

    [Fact]
    public void It_isnt_passed_on_a_second_time()
    {
        Overhear();
        _world.Watch.TellMates("Ann", Trace, _world.Here);
        _world.Here.Add("Cas");
        Assert.Null(_world.Watch.TellMates("Ben", Trace, _world.Here));
        Assert.Null(_world.Watch.Book.Known("Cas", Trace));
        Assert.False(_world.Watch.MayTell(_world.Watch.Book.Known("Ben", Trace)!.Value.Hearing));
    }

    [Fact]
    public void Pressing_it_again_and_again_tells_nobody_twice()
    {
        Overhear();
        Assert.Single(_world.Watch.TellMates("Ann", Trace, _world.Here)!);
        int huds = _world.Huds.Count;
        for (int i = 0; i < 50; i++)
            Assert.Empty(_world.Watch.TellMates("Ann", Trace, _world.Here)!);
        Assert.Equal(huds, _world.Huds.Count);
        Assert.Equal(1, _world.Watch.Book.Known("Ben", Trace)!.Value.Hearing.Times);
    }

    [Fact]
    public void Whoever_made_it_or_was_in_it_doesnt_tell_and_nobody_tells_what_they_dont_know()
    {
        Overhear();
        _world.Faction["Thief"] = "Red";
        Assert.Null(_world.Watch.TellMates("Thief", Trace, _world.Here));
        Assert.Null(_world.Watch.TellMates("Stranger", Trace, _world.Here));
        Assert.Null(_world.Watch.TellMates("Ann", "t:999", _world.Here));
    }

    [Fact]
    public void Told_of_one_that_they_were_in_they_keep_what_they_have()
    {
        Overhear();
        _world.Watch.Book.Were(new OpeningMark(Trace, _world.Watch.Book.Of(Trace)!.Newest, "", new Spot(), 50), "Ben", 1800);
        Assert.Empty(_world.Watch.TellMates("Ann", Trace, _world.Here)!);
        Assert.True(_world.Watch.Book.Known("Ben", Trace)!.Value.Hearing is { Was: true, From: null });
    }

    [Fact]
    public void Hearing_the_next_opening_themselves_they_can_tell_that_one()
    {
        Overhear();
        _world.Watch.TellMates("Ann", Trace, _world.Here);
        _world.Add("Ben", 200);
        Overhear();
        Assert.Null(_world.Watch.Book.Known("Ben", Trace)!.Value.Hearing.From);
        Assert.True(_world.Watch.MayTell(_world.Watch.Book.Known("Ben", Trace)!.Value.Hearing));
    }

    [Fact]
    public void The_HUD_shows_it_only_as_long_as_it_does_for_who_told_it_and_only_if_the_server_wants()
    {
        Overhear();
        _world.Watch.TellMates("Ann", Trace, _world.Here);
        Assert.Contains(_world.Huds, h => h.Player == "Ben");
        var quiet = new SignatureWorld { Rules = new WormholeConfig { EmitSignal = false } };
        SignatureWorld.Ship thief = quiet.Add("Thief", 0);
        quiet.Add("Ann", 300);
        quiet.Here.Add("Ben");
        (quiet.Faction["Ann"], quiet.Faction["Ben"]) = ("Red", "Red");
        quiet.Open(thief, 900);
        quiet.Run(1);
        Assert.Single(quiet.Watch.TellMates("Ann", quiet.Watch.Book.KnownBy("Ann")[0].Trace.Id, quiet.Here)!);
        Assert.Empty(quiet.Huds);
    }

    [Fact]
    public void A_server_that_doesnt_want_sharing_lets_nobody_tell()
    {
        Overhear();
        _world.Rules = new WormholeConfig { SharePlaces = false };
        Assert.Null(_world.Watch.TellMates("Ann", Trace, _world.Here));
    }

    [Fact]
    public void Its_line_says_who_told_it_and_needs_an_antenna()
    {
        Overhear();
        _world.Watch.TellMates("Ann", Trace, _world.Here);
        _world.Restart();
        var file = new PlacesFile();
        var (book, goals) = (new PlaceBook(file), new GoalBook(file));
        var stations = new Dictionary<string, StationPlace>();
        var rows = new PlaceRows(book, goals, new Aims(goals, book, () => stations, _world.Watch), () => stations, p => p, _world.Watch);
        PlaceRow Line(string player, bool antenna) => rows.For(player, "d", new Vector3D(1e6, 0, 0), true, _world.Rules, [], out _, antenna).Single(r => r.Heard != null);
        Assert.StartsWith("from Ann, ", Line("Ben", true).Sub);
        Assert.Null(Line("Ben", true).Why);
        Assert.Equal(SignatureTexts.NeedsAntenna, Line("Ben", false).Why);
        Assert.Null(Line("Ben", true).Tells);
        Assert.True(Line("Ann", true).Tells);
    }
}
