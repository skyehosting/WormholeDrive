using System.Text.Json;
using System.Text.Json.Serialization;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>A game of 0.8.33 beside a server of today, and a save of today in a server of 0.8.33.</summary>
public class OldFriendsTests
{
    private static readonly JsonSerializerOptions Options = new() { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    [Fact]
    public void An_older_game_reads_todays_news()
    {
        Released.News Old(News now) => Assert.IsType<Released.News>(Released.News.Parse(now.ToJson()));
        Assert.Equal(Released.News.Version, News.Version);     // another number would turn it away
        Released.RulesNews rules = Assert.IsType<Released.RulesNews>(Old(new News { Rules = new RulesNews(true) { Untouched = true, Web = 1, Style = "Citizen", Knows = [ServerWords.Shutdown] } }).Rules);
        Assert.Equal((true, true, 1f, "Citizen"), (rules.ReplaceFastTravel, rules.Untouched, rules.Web, rules.Style));
        Released.News hint = Old(new News { Hint = new Hint(Hint.Entry, "Wormhole", "1,200 km.") });
        Assert.Null(hint.Notice);
        Assert.Null(hint.Mouth);
        Released.Notice notice = Assert.IsType<Released.Notice>(Old(new News { Notice = new Notice("Wormhole", "The tunnel was shut down.", Tone.Refused) }).Notice);
        Assert.Equal(("The tunnel was shut down.", Released.Tone.Refused), (notice.Text, notice.Tone));
        var mouth = new MouthNews(5, new Vector3D(1, 2, 3), new Vector3D(1, 0, 0), 25, MouthKind.Gate, 3, double.PositiveInfinity, 7) { Flicker = true };
        Released.MouthNews old = Assert.IsType<Released.MouthNews>(Old(new News { Mouth = mouth }).Mouth);
        Assert.Equal((5L, 25.0, Released.MouthKind.Gate, double.PositiveInfinity, 7, true), (old.Id, old.Radius, old.Kind, old.ClosesAt, old.Seed, old.Flicker));
        Assert.Equal(9, Old(new News { Closing = new MouthClosing(5, 9) }).Closing!.ClosesAt);
    }

    [Fact]
    public void Todays_game_reads_an_older_servers_news()
    {
        News now = Assert.IsType<News>(News.Parse(new Released.News { Rules = new Released.RulesNews(false) { Style = "Classic" } }.ToJson()));
        Assert.Null(now.Rules!.Knows);     // it says nothing, so nothing new is asked of it
        Assert.Null(now.Hint);
    }

    [Fact]
    public void An_older_server_carries_on_with_todays_notes()
    {
        var note = new TripNote(12, 40, 300, 100, 5, 2, 30, 3, 50, 60, false, new Vector3D(1, 2, 3), 25, 50, 1200, [], [])
        {
            Still = true, Way = new Vector3D(0, 1, 0), Owners = ["a", "b"], OwnersGate = true, DropAt = new Vector3D(9, 9, 9), DropAxis = new Vector3D(0, 1, 0), DropWhy = DropWhy.Shut,
        };
        Released.TripNote old = Assert.IsType<Released.TripNote>(JsonSerializer.Deserialize<Released.TripNote>(JsonSerializer.Serialize(note, Options), Options));
        Assert.Equal((12.0, 40.0, 300.0, 100.0, 3, true), (old.Entered, old.Seconds, old.Cruise, old.Home, old.Seed, old.Still));
        Assert.Equal(note.Along(30), old.Along(30));

        TripNote plain = new(12, 40, 300, 100, 5, 2, 30, 3, 50, 60, false, new Vector3D(1, 2, 3), 25, 50, 1200, [], []);
        Assert.Equal(JsonSerializer.Serialize(new Released.TripNote(12, 40, 300, 100, 5, 2, 30, 3, 50, 60, false, new Vector3D(1, 2, 3), 25, 50, 1200, [], []), Options), JsonSerializer.Serialize(plain, Options));
    }

    [Fact]
    public void Todays_server_carries_on_with_older_notes()
    {
        var old = new Released.TripNote(12, 40, 300, 100, 5, 2, 30, 3, 50, 60, false, new Vector3D(1, 2, 3), 25, 50, 1200, [], []);
        TripNote now = Assert.IsType<TripNote>(JsonSerializer.Deserialize<TripNote>(JsonSerializer.Serialize(old, Options), Options));
        Assert.Equal(old.Along(30), now.Along(30));
        Assert.Null(now.Way);
        Assert.Null(now.Owners);      // it belongs to nobody: no switch ends it, and it arrives
        Assert.Null(now.DropAt);
        Assert.False(now.OwnersGate);
    }
}
