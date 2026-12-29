using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What everybody reads before, while and after a tunnel is shut on them.</summary>
public class ShutdownTextTests
{
    [Fact]
    public void Whoever_drops_out_reads_where_they_are()
    {
        Assert.Equal("The tunnel was shut down. You are out 43% of the way: 518 km from the entrance, 686 km from the exit.", ShutdownText.Out(DropWhy.Shut, 518, 686, away: false));
        Assert.StartsWith("The generator was switched off. You are out 43%", ShutdownText.Out(DropWhy.Switch, 518, 686, away: false));
        Assert.StartsWith("The wormhole collapsed. You are out", ShutdownText.Out(DropWhy.Collapse, 518, 686, away: false));
        Assert.Equal("While you were away: the tunnel was shut down. You came out 518 km from the entrance.", ShutdownText.Out(DropWhy.Shut, 518, 686, away: true));
        Assert.Equal("The tunnel was shut down. You are out, 1.5 km from the entrance.", ShutdownText.Out(DropWhy.Shut, 1.5, null, away: false));   // the dark: nobody says where it would have led
        Assert.StartsWith("The tunnel was shut down.", ShutdownText.Out("a word from a later version", 1, 2, away: false));
        Assert.DoesNotContain("NaN", ShutdownText.Out(null, 0, 0, away: false));
    }

    [Fact]
    public void At_an_entrance_it_says_how_far_and_who_can_shut_it()
    {
        Assert.Equal("1,200 km. Its opener can shut it while you are inside.", EntryLine.Text(null, 1200, canBeShut: true, hasDrive: true));
        Assert.Equal("1,200 km. Its opener can shut it while you are inside. You have no wormhole generator. If this tunnel is shut, you are on your own.", EntryLine.Text(null, 1200, canBeShut: true, hasDrive: false));
        Assert.Equal("1,200 km.", EntryLine.Text(null, 1200, canBeShut: false, hasDrive: false));
        Assert.Equal("To Kemik Station.", EntryLine.Text("Kemik Station", 1200, canBeShut: false, hasDrive: false));   // the server's own: nobody can shut them
    }

    [Fact]
    public void It_is_said_to_whoever_flies_up_to_it_from_the_right_side()
    {
        Vector3D centre = new(1000, 0, 0), axis = new(1, 0, 0);
        bool At(double x, double y, Vector3D v) => EntryLine.Approaches(new Vector3D(x, y, 0), v, centre, axis, 50);
        Assert.True(At(700, 0, new(30, 0, 0)));
        Assert.True(At(700, 40, new(30, 5, 0)));
        Assert.False(At(700, 0, new(-30, 0, 0)));      // flies away
        Assert.False(At(700, 0, default));             // parked
        Assert.False(At(700, 0, new(0, 30, 0)));       // goes by
        Assert.False(At(400, 0, new(30, 0, 0)));       // still far off
        Assert.False(At(1200, 0, new(-30, 0, 0)));     // from behind: another way in, which has its own warning
    }

    [Fact]
    public void Who_was_away_is_told_once_and_the_newest_only()
    {
        var journal = new TripJournal(Path.Combine(Path.GetTempPath(), "never-written.json"), eager: false);
        Assert.DoesNotContain("Untold", journal.Dump());          // the file reads as before while there is nothing
        journal.Untold.Keep(7, "first");
        journal.Untold.Keep(7, "second");
        journal.Untold.Keep(8, "other");
        journal.Untold.Tick(10 * 86400);
        var again = new TripJournal(Path.Combine(Path.GetTempPath(), "never-written.json"), eager: false);
        Assert.True(again.LoadFrom(journal.Dump()));
        Assert.Equal("second", again.Untold.Take(7));
        Assert.Null(again.Untold.Take(7));
        again.Untold.Tick(20.5 * 86400);                          // thirty days of running, those before the restart too
        Assert.Null(again.Untold.Take(8));
        Assert.True(again.LoadFrom("""{"NextLane":3,"Ends":{},"Untold":[null,{"Who":1,"Text":null,"Left":5},{"Who":2,"Text":"x","Left":5}]}"""));
        Assert.Equal([2L], again.Untold.All.Select(w => w.Who));
    }

    [Fact]
    public void A_hint_travels_and_an_older_game_reads_past_it()
    {
        News told = new() { Hint = new Hint(Hint.Entry, "Wormhole", "1,200 km.") };
        Assert.Equal(told, News.Parse(told.ToJson()));
        Assert.Null(News.Parse(told.ToJson())!.Notice);
    }
}
