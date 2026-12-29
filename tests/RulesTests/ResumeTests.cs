using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class ResumeTests
{
    private static TripNote Note(double entered, double home, double behind = 0, double seconds = 20) =>
        new(entered, seconds, 100, home, behind, 105, 40, 3, -40, -24, false, new Spot(0, 0, 0), 105, 76, 2000, [], []);

    private static readonly TripNote[] Convoy = [Note(0, 0), Note(4, -153, 560), Note(5, -296, 560), Note(9, -440, 560)];

    /// <summary>A world saved at any moment, with the ships that were in there just then: each goes on exactly from where it was.</summary>
    [Theory]
    [InlineData(1), InlineData(4.5), InlineData(7), InlineData(14), InlineData(19.5), InlineData(21), InlineData(24.5), InlineData(27)]
    public void Ships_go_on_from_where_a_save_caught_them(double saved)
    {
        TripNote[] inside = Convoy.Where(n => saved >= n.Entered && saved < n.Entered + n.Seconds).ToArray();
        // (Found in any order.)
        TripNote[] found = Enumerable.Reverse(inside).ToArray();
        var match = Resume.Match(Convoy, found.Select(n => n.Along(saved)).ToList());
        Assert.NotNull(match);
        for (int i = 0; i < found.Length; i++)
        {
            Assert.Same(found[i], match[i].Note);
            Assert.Equal(saved - found[i].Entered, match[i].Elapsed, 0.1);
        }
    }

    [Fact]
    public void A_ship_alone_is_enough_and_strangers_are_not_guessed_at()
    {
        var one = Resume.Match([Note(0, 0, seconds: 80)], [4321]);
        Assert.InRange(one![0].Elapsed, 43, 44);
        Assert.Null(Resume.Match([Note(0, 0)], [1000, 900]));          // more ships than ever went in
        Assert.Null(Resume.Match([Note(0, 0)], [90_000]));             // nowhere it could have been
    }

    [Fact]
    public void The_journal_keeps_the_notes()
    {
        string file = Path.Combine(Path.GetTempPath(), $"wormhole-journal-{Guid.NewGuid():N}.json");
        try
        {
            new TripJournal(file).Record(7, new TripEnd(new Spot(1, 2, 3), new Spot(0, 0, -1), 100) { Notes = Convoy }, 8);
            TripNote[] again = TripJournal.Read(file).EndOf(7)!.Notes!;
            Assert.Equal(4, again.Length);
            Assert.Equal(Convoy[2].Along(12.3), again[2].Along(12.3), 9);
        }
        finally { File.Delete(file); }
    }

    /// <summary>A lane lies the way its entrance leads. Read along the way its exit leads, a trip between two ends that face different
    /// ways came out short after a restart: half as far at 60 degrees, back at the start from 90 on.</summary>
    [Theory]
    [InlineData(0), InlineData(30), InlineData(60), InlineData(90), InlineData(120), InlineData(180)]
    public void How_its_ends_face_makes_no_difference_to_how_far_it_has_come(double degrees)
    {
        double turn = degrees * Math.PI / 180;
        Vector3D way = new(0, 0, -1), exit = new(Math.Sin(turn), 0, -Math.Cos(turn));
        TripNote note = Note(0, 0) with { Way = way };
        TripEnd end = Kept(new TripEnd(new Spot(9, 9, 9), exit, 76) { Notes = [note] });
        Vector3D stands = way * note.Along(12);
        var match = Resume.Match(end.Notes!, [Vector3D.Dot(stands, Vector3D.Normalize(end.LaneAxis()))]);
        Assert.NotNull(match);
        Assert.Equal(12, match[0].Elapsed, 0.1);
        Assert.Equal(exit, (Vector3D)end.Axis);     // it still comes out the way its exit leads
    }

    [Fact]
    public void A_note_from_before_says_neither_its_way_nor_whose_it_was_and_reads_as_it_did()
    {
        const string old = """{"NextLane":2,"Ends":{"1":{"Exit":{"X":1,"Y":2,"Z":3},"Axis":{"X":0,"Y":0,"Z":-1},"ExitSpeed":76,"GyrosOff":[],"Dampened":[],"Notes":[{"Wreck":false,"Still":true,"Course":{},"Entered":0,"Seconds":20,"Cruise":100,"Home":0,"Behind":0,"Wide":105,"Size":40,"Seed":3,"SpeedIn":-40,"SpeedOut":-24,"Dark":false,"Entrance":{"X":0,"Y":0,"Z":0},"Radius":105,"ExitSpeed":76,"Kilometres":2000,"GyrosOff":[],"Dampened":[]}]}}}""";
        TripJournal journal = Unwritten();
        Assert.True(journal.LoadFrom(old));
        TripEnd end = journal.EndOf(1)!;
        Assert.Equal(new Spot(0, 0, -1), end.LaneAxis());
        TripNote note = Assert.Single(end.Notes!);
        Assert.Null(note.Owners);
        Assert.False(note.OwnersGate);
        Assert.True(note.Still);
        string again = journal.Dump();      // and nothing new is written where there is nothing to say
        Assert.DoesNotContain("Owners", again);
        Assert.DoesNotContain("Way", again);
    }

    [Fact]
    public void A_note_keeps_whose_tunnel_it_was()
    {
        TripNote note = Kept(new TripEnd(new Spot(1, 2, 3), new Spot(0, 0, -1), 76) { Notes = [Note(0, 0) with { Owners = ["a", "b"], OwnersGate = true }] }).Notes![0];
        Assert.Equal(["a", "b"], note.Owners!);
        Assert.True(note.OwnersGate);
    }

    private static TripJournal Unwritten() => new(Path.Combine(Path.GetTempPath(), $"wormhole-unused-{Guid.NewGuid():N}.json"), eager: false);

    /// <summary>As it is read again after a save.</summary>
    private static TripEnd Kept(TripEnd end)
    {
        TripJournal saved = Unwritten(), loaded = Unwritten();
        saved.Record(1, end, 2);
        Assert.True(loaded.LoadFrom(saved.Dump()));
        return loaded.EndOf(1)!;
    }

    /// <summary>A save 0.1 s after a tunnel was shut on them: the note has the place where each comes out, and the old exit isn't theirs any more.</summary>
    [Fact]
    public void A_save_between_the_press_and_coming_out_keeps_the_place()
    {
        TripNote[] notes = [Note(0, 0) with { Way = new Spot(0, 0, 1) }, Note(4, -153, 560) with { Way = new Spot(0, 0, 1) }];
        var journal = new TripJournal(Path.Combine(Path.GetTempPath(), "never-written.json"), eager: false);
        journal.Record(3, new TripEnd(new Spot(9, 9, 9), new Spot(0, 1, 0), 80) { Notes = notes }, 4);
        Assert.Equal(new Spot(9, 9, 9), journal.EndOf(3)!.WayOut().At);
        TripNote dropped = notes[0] with { DropAt = new Spot(1, 2, 3), DropAxis = new Spot(1, 0, 0), DropWhy = "switch" };
        journal.Revise(3, notes[0], dropped);

        TripEnd half = Again(journal).EndOf(3)!;
        Assert.Equal(new Spot(1, 2, 3), half.Notes![0].DropAt);
        Assert.Equal("switch", half.Notes[0].DropWhy);
        Assert.Null(half.Notes[1].DropAt);                        // all but at the exit: arrives there
        Assert.Equal(new Spot(9, 9, 9), half.WayOut().At);

        journal.Revise(3, notes[1], notes[1] with { DropAt = new Spot(4, 5, 6), DropAxis = new Spot(1, 0, 0), DropWhy = "switch" });
        TripEnd all = Again(journal).EndOf(3)!;
        Assert.All(all.Notes!, n => Assert.NotNull(n.DropAt));
        Assert.Equal((new Spot(4, 5, 6), new Spot(1, 0, 0)), all.WayOut());   // whoever is found in there without a trip isn't sent to an exit nobody reached
        // They still stand where the clock had them, so each is found again.
        var match = Resume.Match(all.Notes!, [all.Notes![1].Along(9), all.Notes[0].Along(9)]);
        Assert.Equal(new Spot(4, 5, 6), match![0].Note.DropAt);
        Assert.Equal(new Spot(1, 2, 3), match[1].Note.DropAt);
    }

    /// <summary>Ten dropped out, two a tick, and the save falls in between: those already out must not be missed among those still in there.</summary>
    [Fact]
    public void Those_already_out_are_not_looked_for()
    {
        TripNote[] ten = Enumerable.Range(0, 10).Select(i => Note(i * 0.4, -150 * i) with { DropAt = new Spot(i, 0, 0), DropAxis = new Spot(1, 0, 0) }).ToArray();
        var journal = new TripJournal(Path.Combine(Path.GetTempPath(), "never-written.json"), eager: false);
        journal.Record(3, new TripEnd(new Spot(9, 9, 9), new Spot(0, 1, 0), 80) { Notes = ten }, 4);
        double saved = 10;
        double[] left = [ten[8].Along(saved), ten[9].Along(saved)];
        Spot?[] theirs = [new Spot(8, 0, 0), new Spot(9, 0, 0)];
        Assert.NotEqual(theirs, Resume.Match(journal.EndOf(3)!.Notes!, left)?.Select(m => m.Note.DropAt) ?? []);   // with the others' notes still there, the two are taken for two of those
        foreach (TripNote gone in ten.Take(8))
            journal.OutEarly(3, gone);
        var match = Resume.Match(Again(journal).EndOf(3)!.Notes!, left);
        Assert.Equal(theirs, match!.Select(m => m.Note.DropAt));
        journal.OutEarly(3, journal.EndOf(3)!.Notes![0]);
        journal.OutEarly(3, journal.EndOf(3)!.Notes![0]);
        Assert.Single(journal.EndOf(3)!.Notes!);                   // the last note stays: it says where the lane comes out
    }

    private static TripJournal Again(TripJournal journal)
    {
        var read = new TripJournal(Path.Combine(Path.GetTempPath(), "never-written.json"), eager: false);
        Assert.True(read.LoadFrom(journal.Dump()));
        return read;
    }

    [Fact]
    public void A_note_says_nothing_of_a_drop_that_never_was()
    {
        string plain = System.Text.Json.JsonSerializer.Serialize(Note(0, 0));
        Assert.DoesNotContain("Drop", plain);
    }
}
