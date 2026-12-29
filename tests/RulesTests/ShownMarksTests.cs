using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class ShownMarksTests
{
    private readonly ShownMarks _marks = new();
    private static SignatureNews Mark(string id, double km, double left = 120) => new(id, $"mark {id}", false, new Vector3D(km * 1000, 0, 0), left);
    private string Now(double eyeKm, int most, double now)
    {
        _marks.Pass(new Vector3D(eyeKm * 1000, 0, 0), most, now);
        return string.Join(" ", _marks.Shown.Select(m => m.Id));
    }

    [Fact]
    public void The_nearest_few_show()
    {
        for (int i = 1; i <= 7; i++)
            _marks.Take(Mark($"t:{i}", 100 * i), 0);
        Assert.Equal("t:1 t:2 t:3 t:4 t:5", Now(0, 5, 1));
        Assert.Equal("t:7 t:6 t:5", Now(800, 3, 2));
        Assert.Equal("", Now(800, 0, 3));
    }

    [Fact]
    public void Each_goes_when_its_time_is_up_and_the_next_takes_its_place()
    {
        _marks.Take(Mark("t:1", 1, 50), 0);
        _marks.Take(Mark("t:2", 2), 0);
        Assert.Equal("t:1", Now(0, 1, 49));
        Assert.Equal("t:2", Now(0, 1, 50));
        Assert.Equal("", Now(0, 1, 120));
        Assert.False(_marks.Pass(default, 5, 121));
    }

    [Fact]
    public void A_newer_one_takes_the_place_of_older_ones()
    {
        _marks.Take(Mark("t:1", 1), 0);
        _marks.Take(Mark("t:2", 60) with { Instead = ["t:1"] }, 5);
        Assert.Equal("t:2", Now(0, 5, 6));
        _marks.Take(Mark("t:2", 70), 10);                       // the same drive again: where it is now
        Assert.True(_marks.Pass(default, 5, 11));
        Assert.Equal(new Vector3D(70_000, 0, 0), (Vector3D)Assert.Single(_marks.Shown).At);
    }

    [Fact]
    public void What_is_taken_back_goes_at_once()
    {
        _marks.Take(Mark("t:1", 1), 0);
        _marks.Take(Mark("t:2", 2), 0);
        Now(0, 5, 1);
        _marks.Take(Mark("t:1", 1, 0), 2);
        Assert.Equal("t:2", Now(0, 5, 3));
        _marks.Take(Mark("t:2", 2, 0), 4);
        Assert.Equal("", Now(0, 5, 4));
    }

    [Fact]
    public void Nothing_changes_nothing()
    {
        Assert.False(_marks.Pass(default, 5, 0));
        _marks.Take(Mark("t:1", 1), 0);
        Assert.True(_marks.Pass(default, 5, 1));
        Assert.False(_marks.Pass(default, 5, 2));
    }

    [Fact]
    public void It_comes_through_as_it_was_sent_and_an_older_game_reads_the_rest()
    {
        var news = new News { Signature = Mark("t:9", 700) with { Instead = ["t:3"] }, Notice = new Notice("a", "b", Tone.Info) };
        News back = News.Parse(news.ToJson())!;
        Assert.Equal(("t:9", 120.0, "t:3"), (back.Signature!.Id, back.Signature.Left, back.Signature.Instead!.Single()));
        Assert.Equal("b", News.Parse(news.ToJson().Replace("\"Signature\"", "\"SomethingNewer\""))!.Notice!.Text);
        Assert.Equal(HelpState.Calling, News.Parse(new News { Places = new PlacesNews(1, "d", new PlacesHead("t:9") { Help = HelpState.Calling }, []) }.ToJson())!.Places!.Head.Help);
        Assert.Equal(HelpState.None, News.Parse("""{"Places":{"Round":1,"Drive":"d","Head":{"Goal":null},"Rows":[]}}""")!.Places!.Head.Help);
    }
}
