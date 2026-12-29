using System.Diagnostics;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Signatures of wormholes that open: who has them, under which name, and for how long.</summary>
public class SignatureBookTests
{
    private const double Life = 1800, Hud = 120;
    private static readonly HashSet<string> Nobody = [], Anna = ["anna"];
    private static readonly Whose Whale = new("drive1", "anna", "Blue Whale");
    private readonly SignatureShelf _shelf = new();
    private readonly SignatureBook _book;

    public SignatureBookTests() => _book = new SignatureBook(_shelf, new Random(5));

    private static Vector3D Km(double x, double y = 0) => new(x * 1000, y * 1000, 0);
    private OpeningMark In(double km, Whose? whose = null, double metres = 100) => _book.Open(SignatureEnd.In, whose ?? Whale, Km(km), metres, Life);
    private OpeningMark Out(double km, string code, Whose? whose = null) => _book.Open(SignatureEnd.Out, whose ?? Whale, Km(km), 100, Life, code);

    [Fact]
    public void Both_ends_of_a_wormhole_have_one_code_and_strangers_read_no_name()
    {
        OpeningMark a = In(0), b = Out(1000, a.Code);
        Assert.Matches("^[B-Z]{2}-[0-9]{2}$", a.Code);
        Assert.Equal(a.Code, b.Code);
        _book.Hear(a, "cole", Life, Hud);
        KnownTrace known = _book.KnownBy("cole").Single();
        Assert.Equal($"{a.Code} way in, medium", SignatureTexts.Full(known, own: false, sizes: true));
        Assert.Equal($"{a.Code} way in", SignatureTexts.Full(known, own: false, sizes: false));
        Assert.Equal("Blue Whale way in, medium", SignatureTexts.Full(known, own: true, sizes: true));
        Assert.Null(_book.Known("cole", b.Trace));                     // nobody has told him of the exit
        Assert.Null(_book.Known("dora", a.Trace));
    }

    [Theory]
    [InlineData(20, "small"), InlineData(60, "small"), InlineData(61, "medium"), InlineData(250, "medium"), InlineData(251, "huge")]
    public void The_size_is_one_word(double metres, string word) => Assert.Equal(word, SignatureTexts.Size(metres));

    [Fact]
    public void Codes_are_never_twice_among_the_living()
    {
        for (int i = 0; i < 3000; i++)
            In(0, new Whose($"d{i}", "", ""));
        Assert.Equal(3000, _book.All.Select(t => t.Code).Distinct().Count());
    }

    [Fact]
    public void When_every_short_code_is_taken_there_are_longer_ones()
    {
        var all = new HashSet<string>(from a in "BCDFGHJKLMNPRSTVWXZ" from b in "BCDFGHJKLMNPRSTVWXZ" from n in Enumerable.Range(0, 100) select $"{a}{b}-{n:00}");
        Assert.Matches("^[A-Z]{2}-[0-9]{3}$", SignatureCodes.New(new Random(1), all));
    }

    [Fact]
    public void Fourteen_openings_on_the_spot_are_one_signature_and_further_away_it_is_a_new_one()
    {
        for (int i = 0; i < 14; i++)
            _book.Hear(In(i), "cole", Life, Hud);
        KnownTrace one = _book.KnownBy("cole").Single();
        Assert.EndsWith(", medium, 14 openings", SignatureTexts.Full(one, false, true));
        Assert.Equal((Spot)Km(13), one.Hearing.At);
        OpeningMark far = In(13 + 51);
        _book.Hear(far, "cole", Life, Hud);
        Assert.Equal(2, _book.KnownBy("cole").Count);
        Assert.NotEqual(one.Trace.Code, far.Code);
        Assert.NotEqual(one.Trace.Code, In(13).Code);                 // back again: still nobody can tell that it is the same ship
    }

    [Fact]
    public void The_same_place_after_its_time_is_a_new_signature()
    {
        string first = In(0).Trace;
        _book.Pass(Life + 1, Nobody);
        Assert.NotEqual(first, In(0).Trace);
    }

    [Fact]
    public void Two_drives_in_one_place_are_two_signatures()
    {
        Assert.NotEqual(In(0).Trace, In(0, new Whose("drive2", "ben", "Red")).Trace);
        Assert.NotEqual(_book.Open(SignatureEnd.Gate, Whale, Km(0), 50, Life).Trace, In(0).Trace);
    }

    [Fact]
    public void Who_missed_an_opening_is_not_told_of_it_by_the_one_they_heard_before()
    {
        _book.Hear(In(0), "cole", Life, Hud);
        _book.Hear(In(40), "eve", Life, Hud);                         // the same signature, but Cole's antenna was off
        Assert.Equal((Spot)Km(0), _book.KnownBy("cole").Single().Hearing.At);
        Assert.Equal((Spot)Km(40), _book.KnownBy("eve").Single().Hearing.At);
        Assert.Equal(1, _book.KnownBy("cole").Single().Hearing.Times);
    }

    [Fact]
    public void What_was_overheard_runs_out_whether_one_is_here_or_not_and_what_one_was_in_waits()
    {
        OpeningMark a = In(0);
        _book.Hear(a, "cole", Life, Hud);
        _book.Were(a, "anna", Life);
        for (int i = 0; i < 24; i++)
            Assert.Empty(_book.Pass(60, Nobody));
        Assert.Equal(360, _book.Known("cole", a.Trace)!.Value.Hearing.Left, 3);
        Faded gone = Assert.Single(_book.Pass(400, Nobody));
        Assert.Equal(("cole", a.Trace), (gone.Player, gone.Trace.Id));
        Assert.Equal(Life, _book.Known("anna", a.Trace)!.Value.Hearing.Left);
        Assert.Empty(_book.Pass(Life - 1, Anna));
        Assert.Equal("anna", Assert.Single(_book.Pass(2, Anna)).Player);
        Assert.Empty(_book.All);
        Assert.Null(_book.Of(a.Trace));
    }

    [Fact]
    public void Who_never_comes_back_does_not_fill_the_save_for_ever()
    {
        _book.Were(In(0), "anna", Life);
        for (int day = 0; day < 31; day++)
            _book.Pass(86_400, Nobody);
        Assert.Empty(_book.All);
    }

    [Fact]
    public void The_crew_that_opened_it_has_no_mark_and_is_not_told_twice()
    {
        OpeningMark a = In(0);
        Assert.True(_book.Were(a, "anna", Life));
        Assert.False(_book.Hear(a, "anna", Life, Hud));               // their own ears hear it too
        Assert.Empty(_book.Marks("anna"));
        Assert.Equal(1, _book.KnownBy("anna").Single().Hearing.Times);
        Assert.True(_book.Hear(In(1), "anna", Life, Hud));            // the next one there may be somebody else's doing
    }

    [Fact]
    public void Who_heard_it_and_then_flew_in_needs_no_antenna_any_more()
    {
        OpeningMark a = In(0);
        _book.Hear(a, "dora", Life, Hud);
        _book.Pass(600, Nobody);
        _book.Were(a, "dora", Life);
        Hearing hearing = _book.Known("dora", a.Trace)!.Value.Hearing;
        Assert.True(hearing is { Was: true, Left: Life, Times: 1 });
        _book.Hear(In(3), "dora", Life, Hud);
        _book.Were(a, "dora", Life);                                  // late word of the older opening doesn't take her back to it
        Assert.Equal((Spot)Km(3), _book.Known("dora", a.Trace)!.Value.Hearing.At);
    }

    [Fact]
    public void A_mark_shows_for_its_time_and_only_the_newest_of_each_drive()
    {
        OpeningMark a = In(0);
        _book.Hear(a, "cole", Life, Hud);
        _book.Pass(100, Nobody);
        OpeningMark b = Out(1000, a.Code);
        _book.Hear(b, "cole", Life, Hud);
        Assert.Equal([a.Trace], _book.OnlyMark("cole", b.Trace));
        Assert.Equal(b.Trace, _book.Marks("cole").Single().Trace.Id);
        Assert.Equal(2, _book.KnownBy("cole").Count);                 // in the list both stay
        _book.Pass(Hud, Nobody);
        Assert.Empty(_book.Marks("cole"));
    }

    [Fact]
    public void An_exit_that_had_to_move_is_known_where_it_opened()
    {
        OpeningMark a = In(0), b = Out(1000, a.Code);
        _book.Were(b, "anna", Life);
        Assert.Equal((Spot)Km(1001), _book.Moved(b, Km(1001)).At);
        Assert.Equal((Spot)Km(1001), _book.KnownBy("anna").Single().Hearing.At);
    }

    [Fact]
    public void Forgotten_is_gone_for_one_and_taken_back_is_gone_for_all()
    {
        OpeningMark help = _book.Open(SignatureEnd.Help, new Whose("gus", "gus", "Gus"), Km(0), 0, Life);
        foreach (string player in new[] { "cole", "eve" })
            _book.Hear(help, player, Life, Life);
        Assert.Equal("Help: Gus", SignatureTexts.Full(_book.KnownBy("cole").Single(), own: false, sizes: true));
        Assert.True(_book.Forget("cole", help.Trace));
        Assert.False(_book.Forget("cole", help.Trace));
        Assert.Equal(["eve"], _book.TakeBack(help.Trace));
        Assert.Empty(_book.KnownBy("eve"));
        Assert.Empty(_book.TakeBack(help.Trace));
    }

    [Fact]
    public void Ten_thousand_come_and_go_and_the_save_is_as_small_as_before()
    {
        var file = new PlacesFile();
        var book = new SignatureBook(file.Signatures, new Random(1));
        var exits = new ExitsUntold(file.Signatures);
        int before = file.Write().Length;
        for (int i = 0; i < 10_000; i++)
        {
            OpeningMark a = book.Open(SignatureEnd.In, new Whose($"d{i % 70}", "x", "Ship"), Km(i % 300 * 100), 50, Life);
            OpeningMark b = book.Open(SignatureEnd.Out, new Whose($"d{i % 70}", "x", "Ship"), Km(i), 50, Life, a.Code);
            exits.Open(b, $"d{i % 70}");
            exits.Hear(b.Number, "cole");
            if (i % 3 > 0)
                exits.CameOut(b.Number, b.At, 90);
            exits.Gone(b.Number);
            book.Hear(a, "cole", Life, Hud);
            book.Were(a, "anna", Life);
            foreach (UntoldExit told in exits.Pass(5))
                book.Hear(told.Opening!, told.Heard.Single(), Life, Hud);
            book.Pass(5, Anna);
        }
        exits.Pass(100);
        book.Pass(2 * Life, Anna);
        Assert.InRange(file.Write().Length, before, before + 12);     // (the numbers have grown)
    }

    [Fact]
    public void A_restart_loses_nothing()
    {
        OpeningMark a = In(0), b = Out(1000, a.Code);
        _book.Hear(a, "cole", Life, Hud);
        _book.Were(b, "anna", Life);
        _book.Pass(60, Nobody);
        var exits = new ExitsUntold(_shelf);
        exits.Open(b, "drive1");
        exits.Hear(b.Number, "cole");
        exits.CameOut(b.Number, Km(1000), 90);
        exits.Pass(30);
        PlacesFile file = PlacesFile.Read(new PlacesFile { Signatures = _shelf }.Write())!;
        var later = new SignatureBook(file.Signatures);
        Assert.Equal((Life - 60, Hud - 60), (later.Known("cole", a.Trace)!.Value.Hearing.Left, later.Known("cole", a.Trace)!.Value.Hearing.Hud));
        Assert.True(later.Known("anna", b.Trace)!.Value.Hearing.Was);
        var exitsLater = new ExitsUntold(file.Signatures);
        Assert.Empty(exitsLater.Pass(59));
        UntoldExit told = Assert.Single(exitsLater.Pass(2));
        Assert.Equal((b.Number, a.Code, "cole"), (told.Opening!.Number, told.Opening.Code, told.Heard.Single()));
        Assert.True(later.Hear(told.Opening, "cole", Life, Hud));
        OpeningMark next = later.Open(SignatureEnd.In, new Whose("d9", "", ""), Km(5), 50, Life);
        Assert.True(next.Number > b.Number && next.Trace != b.Trace && next.Trace != a.Trace);
        Assert.Equal(a.Trace, later.Find(SignatureEnd.In, "drive1", Km(0.1), 1000)!.Id);
    }

    [Theory]
    [InlineData("""{"Signatures":null}"""), InlineData("""{"Signatures":{"Traces":null,"Untold":null,"Stranded":null}}""")]
    [InlineData("""{"Signatures":{"Traces":[null,{"Id":""},{"Id":"t:7","At":{"X":"NaN","Y":0,"Z":0}}],"Untold":[null,{"Opening":null}],"Stranded":{"a":"NaN","b":-1}}}""")]
    public void A_file_somebody_had_their_hands_in_costs_only_what_is_broken(string json)
    {
        SignatureShelf shelf = PlacesFile.Read(json)!.Signatures;
        Assert.Empty(shelf.Traces);
        Assert.Empty(shelf.Untold);
        Assert.Empty(shelf.Stranded);
        new SignatureBook(shelf).Pass(5, Nobody);
    }

    [Fact]
    public void What_a_newer_version_wrote_stays_in_the_file()
    {
        PlacesFile file = PlacesFile.Read("""{"Signatures":{"NextTrace":3,"Later":1,"Traces":[{"Id":"t:9","Newest":40,"Left":10,"Colour":"red","Heard":{"a":{"Left":5,"Mood":2}}}]}}""")!;
        string again = file.Write();
        Assert.Contains("\"Later\": 1", again);
        Assert.Contains("\"Colour\": \"red\"", again);
        Assert.Contains("\"Mood\": 2", again);
        Assert.Equal((10, 41), (file.Signatures.NextTrace, file.Signatures.NextOpening));
    }

    [Fact]
    public void Five_thousand_signatures_are_quickly_saved_read_and_aged()
    {
        for (int i = 0; i < 5000; i++)
        {
            OpeningMark a = In(0, new Whose($"d{i}", "x", "Ship"));
            for (int p = 0; p < 4; p++)
                _book.Hear(a, $"p{(i + p) % 50}", Life, Hud);
        }
        var file = new PlacesFile { Signatures = _shelf };
        PlacesFile.Read(file.Write());                                 // (once for the runtime to get ready)
        _book.Pass(1, Nobody);
        var clock = Stopwatch.StartNew();
        string text = file.Write();
        PlacesFile.Read(text);
        double saved = clock.Elapsed.TotalMilliseconds;
        clock.Restart();
        for (int i = 0; i < 20; i++)
            _book.Pass(1, Nobody);
        double aged = clock.Elapsed.TotalMilliseconds / 20;
        Assert.True(saved < 500, $"saving and reading took {saved:0} ms");   // (planned: 50 ms; a busy test machine gets ten times that)
        Assert.True(aged < 10, $"ageing them took {aged:0.0} ms");            // (planned: below 1 ms, once in five seconds)
    }
}
