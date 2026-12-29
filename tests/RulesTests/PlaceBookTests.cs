using System.Text.Json;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class PlaceBookTests
{
    private const string Ann = "5021", Ben = "77", Vallation = "s:Vallation Station", Kemik = "s:Kemik Station";
    private readonly PlacesFile _file = new();
    private PlaceBook Book => new(_file);
    private GoalBook Goals => new(_file);

    [Fact]
    public void A_station_is_discovered_once_and_belongs_to_who_was_there()
    {
        Assert.Equal(Discovery.New, Book.Discover(Ann, Vallation));
        Assert.Equal(Discovery.Known, Book.Discover(Ann, Vallation));
        Assert.True(Book.Knows(Ann, Vallation));
        Assert.False(Book.Knows(Ben, Vallation));
        Assert.Equal([Vallation], Book.Known(Ann));
    }

    [Fact]
    public void Forgotten_beside_it_a_station_comes_back_only_after_one_was_away() // case 67
    {
        Book.Discover(Ann, Vallation);
        Assert.True(Book.Forget(Ann, Vallation, near: true));
        Assert.Equal(Discovery.Known, Book.Discover(Ann, Vallation)); // still beside it: nothing happens
        Assert.False(Book.Knows(Ann, Vallation));
        Book.Away(Ann, Vallation);
        Assert.Equal(Discovery.Again, Book.Discover(Ann, Vallation)); // no card a second time
        Assert.True(Book.Knows(Ann, Vallation));
        Assert.False(Book.Forget(Ben, Vallation, near: false));
    }

    [Fact]
    public void Five_hundred_places_at_most_and_starred_ones_stay()
    {
        for (int i = 0; i < 500; i++)
            Book.Discover(Ann, $"s:{i}");
        Book.Star(Ann, "s:0");
        Book.Discover(Ann, "s:500");
        Assert.Equal(500, Book.Known(Ann).Count);
        Assert.True(Book.Knows(Ann, "s:0"));
        Assert.False(Book.Knows(Ann, "s:1"));
        Assert.True(Book.Knows(Ann, "s:500"));
    }

    [Fact]
    public void Twenty_points_and_no_more()
    {
        for (int i = 0; i < 20; i++)
            Assert.NotNull(Book.Mark(Ann, new Vector3D(i, 0, 0), null, 20));
        Assert.Null(Book.Mark(Ann, default, "Home", 20));
        Assert.Equal(20, Book.Points(Ann).Select(p => p.Id).Distinct().Count());
        Assert.Equal("Point 20", Book.Points(Ann)[19].Name);
        Book.Forget(Ann, Book.Points(Ann)[6].Id, near: true);
        SetPoint next = Book.Mark(Ann, default, " ", 20)!;
        Assert.Equal("Point 7", next.Name);              // the number that is free,
        Assert.Equal("p:21", next.Id);                   // but an id is never given twice: a drive may still hold the old one
        Assert.Null(Book.Mark(Ben, default, "Home", 0)); // switched off by the rules
    }

    [Theory]
    [InlineData("Home", "Home")]
    [InlineData("  Red \r\n Harbour\t", "Red Harbour")]
    [InlineData("a\u0000b\u202Ec\u200Bd\u2028e", "a b c d e")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Names_are_cleaned(string? given, string kept) => Assert.Equal(kept, PlaceBook.Clean(given)); // case 64

    [Fact]
    public void Names_are_cut_to_forty_and_never_through_a_sign()
    {
        Assert.Equal(40, PlaceBook.Clean(new string('x', 200)).Length);
        string rockets = PlaceBook.Clean("x" + string.Concat(Enumerable.Repeat("\U0001F680", 60)));
        Assert.InRange(rockets.Length, 38, 40);
        Assert.False(char.IsHighSurrogate(rockets[^1]));
    }

    [Fact]
    public void Everybody_has_their_own_names_and_stars()
    {
        Book.Discover(Ann, Vallation);
        Book.Discover(Ben, Vallation);
        Assert.True(Book.Rename(Ann, Vallation, "Market"));
        Assert.True(Book.Star(Ann, Vallation));
        Assert.Equal(("Market", (string?)null), (Book.NameOf(Ann, Vallation), Book.NameOf(Ben, Vallation)));
        Assert.True(Book.Starred(Ann, Vallation));
        Assert.False(Book.Starred(Ben, Vallation));
        Assert.True(Book.Rename(Ann, Vallation, ""));     // empty: the old name is back
        Assert.Null(Book.NameOf(Ann, Vallation));
        SetPoint home = Book.Mark(Ann, default, null, 20)!;
        Book.Rename(Ann, home.Id, "Home");
        Assert.Equal("Home", Book.NameOf(Ann, home.Id));
        Book.Rename(Ann, home.Id, "");
        Assert.Equal("Point 1", Book.NameOf(Ann, home.Id));
        // Nobody names or stars what they don't know: a changed game asking for it gets nothing (case 65).
        Assert.False(Book.Rename(Ben, home.Id, "Mine"));
        Assert.False(Book.Star(Ben, home.Id));
        Assert.False(Book.Star(Ben, "s:Nowhere"));
        Assert.Null(Book.PointOf(Ben, home.Id));
    }

    [Fact]
    public void A_goal_is_used_up_only_by_the_wormhole_it_was_picked_for() // cases 61, 63, 88, 135
    {
        DriveGoal first = Goals.Pick("drive", Vallation, "Vallation Station", Ann, towards: false);
        long opened = first.Pick;
        Assert.Null(Goals.Picked("another"));
        Goals.Pick("drive", Kemik, "Kemik Station", Ben, towards: false);        // picked anew while the wormhole is open
        Goals.Arrived("drive", opened, leg: false);
        Assert.Equal((Kemik, Ben), (Goals.Picked("drive")!.Goal, Goals.Picked("drive")!.By));
        Goals.Arrived("drive", Goals.Picked("drive")!.Pick, leg: true);          // only a part of the way
        Assert.NotNull(Goals.Picked("drive"));
        Goals.Arrived("drive", Goals.Picked("drive")!.Pick, leg: false);
        Assert.Null(Goals.Picked("drive"));
        // The same place picked twice is two picks.
        long once = Goals.Pick("drive", Kemik, "", Ann, false).Pick;
        Assert.NotEqual(once, Goals.Pick("drive", Kemik, "", Ann, false).Pick);
    }

    [Fact]
    public void Straight_ahead_keeps_the_way_back()
    {
        Goals.Left("drive", new Vector3D(1, 2, 3));
        Goals.Pick("drive", PlaceBook.Back, "", Ann, false);
        Assert.True(Goals.Ahead("drive"));
        Assert.False(Goals.Ahead("drive"));
        Assert.Equal(new Vector3D(1, 2, 3), (Vector3D)Goals.Of("drive")!.Back!.Value);
    }

    // The file.

    private PlacesFile Filled()
    {
        Book.Discover(Ann, Vallation);
        Book.Mark(Ann, new Vector3D(13812.4, -48600.1, -304511.9), "Home \"sweet\" Höme", 20);
        Book.Rename(Ann, Vallation, "Market");
        Book.Star(Ann, Vallation);
        Goals.Pick("8d11", Vallation, "Market", Ann, false);
        Goals.Left("8d11", new Vector3D(5, 6, 7));
        _file.Stations["Vallation Station"] = new StationMark(new Spot(1, 2, 3), 200);
        return _file;
    }

    [Fact]
    public void It_reads_back_what_it_wrote()
    {
        string text = Filled().Write();
        PlacesFile read = PlacesFile.Read(text)!;
        Assert.Equal(text, read.Write());
        Assert.Equal("Market", new PlaceBook(read).NameOf(Ann, Vallation));
        Assert.Equal(13812.4, new PlaceBook(read).Points(Ann)[0].At.X);
        Assert.Equal(Discovery.Known, new PlaceBook(read).Discover(Ann, Vallation)); // away, and back: all is as it was
        Assert.Equal(new Spot(5, 6, 7), read.Drives["8d11"].Back);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("{}")]
    [InlineData("""{"Players":null,"Drives":null,"Stations":null}""")]
    public void A_save_without_one_begins_empty(string? text)
    {
        PlacesFile file = PlacesFile.Read(text)!;
        Assert.Empty(file.Players);
        Assert.NotNull(new PlaceBook(file).Mark(Ann, default, "Home", 20));
    }

    [Fact]
    public void Half_a_file_is_told_from_an_empty_one()
    {
        string text = Filled().Write();
        for (int cut = 1; cut < text.Length - 1; cut += 7)
            Assert.Null(PlacesFile.Read(text[..cut]));
        Assert.Null(PlacesFile.Read(new string('\0', 500))); // what a crash of the PC leaves
        Assert.Null(PlacesFile.Read("[1,2]"));
        Assert.Null(PlacesFile.Read("null"));
        Assert.Null(PlacesFile.Read("""{"Players":{"5":{"Points":"none"}}}"""));
    }

    [Fact]
    public void Parts_that_make_no_sense_cost_only_themselves()
    {
        PlacesFile file = PlacesFile.Read("""
            {"NextPoint":1,"NextPick":2,"Players":{"5021":{"Known":["s:A",null,"","s:A"],"Points":[null,{"Id":"p:9","Name":null,"At":{"X":1,"Y":2,"Z":3}},{"Id":"p:9","Name":"twice","At":{"X":1,"Y":2,"Z":3}},{"Id":"p:10","Name":"x","At":{"X":"NaN","Y":2,"Z":3}}],"Names":{"s:A":"\n"},"Stars":null,"Away":-5},"6":null},
             "Drives":{"d":{"Goal":"p:9","Pick":41,"Name":"a\nb","By":null}},"Stations":{"A":{"Middle":{"X":1,"Y":2,"Z":3},"Zone":-1},"B":null}}
            """)!;
        Assert.Equal(["s:A"], file.Players["5021"].Known);
        SetPoint only = Assert.Single(file.Players["5021"].Points);
        Assert.Equal(("p:9", "Point"), (only.Id, only.Name));
        Assert.Empty(file.Players["5021"].Names);
        Assert.Empty(file.Stations);
        Assert.Equal((10, 42, "a b"), (file.NextPoint, file.NextPick, file.Drives["d"].Name));
    }

    [Fact]
    public void What_a_newer_version_wrote_is_kept()
    {
        const string Newer = """{"Version":2,"Traces":[{"Id":"t:1"}],"Players":{"5021":{"Known":["s:A"],"Shared":["p:1"],"Points":[{"Id":"p:1","Name":"Home","At":{"X":1,"Y":2,"Z":3},"Colour":"red"}]}},"Drives":{"d":{"Goal":"s:A","Later":7}},"Stations":{"A":{"Middle":{"X":1,"Y":2,"Z":3},"Zone":200,"Gates":4}}}""";
        PlacesFile file = PlacesFile.Read(Newer)!;
        new PlaceBook(file).Rename(Ann, "p:1", "Base");
        using JsonDocument again = JsonDocument.Parse(file.Write());
        JsonElement root = again.RootElement, player = root.GetProperty("Players").GetProperty("5021");
        Assert.Equal(2, root.GetProperty("Version").GetInt32());
        Assert.Equal("t:1", root.GetProperty("Traces")[0].GetProperty("Id").GetString());
        Assert.Equal("p:1", player.GetProperty("Shared")[0].GetString());
        Assert.Equal(("Base", "red"), (player.GetProperty("Points")[0].GetProperty("Name").GetString(), player.GetProperty("Points")[0].GetProperty("Colour").GetString()));
        Assert.Equal(7, root.GetProperty("Drives").GetProperty("d").GetProperty("Later").GetInt32());
        Assert.Equal(4, root.GetProperty("Stations").GetProperty("A").GetProperty("Gates").GetInt32());
    }

    [Fact]
    public void The_file_does_not_grow_with_what_comes_and_goes()
    {
        Filled();
        int before = _file.Write().Length;
        for (int i = 0; i < 10_000; i++)
        {
            SetPoint point = Book.Mark(Ben, new Vector3D(i, i, i), $"Stop {i}", 20)!;
            Book.Star(Ben, point.Id);
            Goals.Pick($"gone {i}", point.Id, point.Name, Ben, false);
            Book.Forget(Ben, point.Id, near: false);
        }
        Goals.Pass(86_401, new HashSet<string> { "8d11" });
        Book.Pass(60, new HashSet<string>(), 0);
        Assert.InRange(_file.Write().Length, before, before + 40);
        Assert.NotNull(Goals.Picked("8d11"));
    }

    [Fact]
    public void Who_stays_away_for_long_is_forgotten_only_if_the_rules_say_so()
    {
        Filled();
        var nobody = new HashSet<string>();
        Book.Pass(400 * 86_400.0, nobody, 0);
        Assert.True(Book.Knows(Ann, Vallation));
        Book.Pass(1, new HashSet<string> { Ann }, 30);                 // back again: counted from the start
        Book.Pass(29 * 86_400.0, nobody, 30);
        Assert.True(Book.Knows(Ann, Vallation));
        Book.Pass(2 * 86_400.0, nobody, 30);
        Assert.False(Book.Knows(Ann, Vallation));
    }

    [Fact]
    public void A_drive_that_isnt_seen_for_a_while_keeps_its_goal()
    {
        Goals.Pick("drive", Vallation, "", Ann, false);
        Goals.Pass(80_000, new HashSet<string>());
        Goals.Pass(10, new HashSet<string> { "drive" });
        Goals.Pass(80_000, new HashSet<string>());
        Assert.NotNull(Goals.Picked("drive"));
        Goals.Pass(80_000, new HashSet<string>());
        Assert.Null(Goals.Picked("drive"));
    }

    [Fact]
    public void Five_thousand_places_are_saved_and_read_in_no_time()
    {
        for (int p = 0; p < 50; p++)
            for (int i = 0; i < 100; i++)
                Book.Discover($"player {p}", $"s:station {i}");
        Goals.Pick("d", "s:station 1", "", "player 1", false);
        PlacesFile.Read(_file.Write());
        var clock = System.Diagnostics.Stopwatch.StartNew();
        PlacesFile read = PlacesFile.Read(_file.Write())!;
        Assert.InRange(clock.ElapsedMilliseconds, 0, 250); // (50 ms is the limit in the plan; a busy test machine gets more)
        Assert.Equal(50, read.Players.Count);
    }
}
