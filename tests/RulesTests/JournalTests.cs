using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What a world save keeps of the trips under way, and of the dampeners a wormhole held off just then.</summary>
public class JournalTests
{
    private static TripJournal Journal() => new(Path.Combine(Path.GetTempPath(), $"wormhole-unused-{Guid.NewGuid():N}.json"), eager: false);

    private static TripNote Note(double exitSpeed = 76) =>
        new(0, 20, 100, 0, 0, 105, 40, 3, -40, -24, false, new Spot(0, 0, 0), 105, exitSpeed, 2000, ["Ship|0.00|0.00|2.50"], ["Ship"]);

    /// <summary>A ship saved while it was drawn in, or coasting out: its dampeners come back on after the world is loaded from that save.</summary>
    [Fact]
    public void Dampeners_held_off_at_a_save_come_back_with_it_once()
    {
        TripJournal saved = Journal();
        saved.Record(4, new TripEnd(new Spot(1, 2, 3), new Spot(0, 0, -1), 80) { Notes = [Note()] }, 5);
        string json = saved.Dump([new HeldOff("Ship", new Spot(10, 20, 30)), new HeldOff("Ship docked", new Spot(12, 20, 30))]);

        TripJournal loaded = Journal();
        Assert.True(loaded.LoadFrom(json));
        Assert.Equal(5, loaded.NextLane);
        Assert.Equal(80, loaded.EndOf(4)!.ExitSpeed);
        IReadOnlyList<HeldOff> held = loaded.TakeHeld();
        Assert.Equal(["Ship", "Ship docked"], held.Select(h => h.Name));
        Assert.Equal(new Spot(12, 20, 30), held[1].At);
        Assert.Empty(loaded.TakeHeld());    // put right once, never again
    }

    /// <summary>A docked ship saved after its trip began and before the game moved it: its gyros too, each grid's own.</summary>
    [Fact]
    public void A_ship_saved_at_the_entrance_with_its_trip_begun_has_its_gyros_and_dampeners_noted()
    {
        List<HeldOff> notes = HeldOff.GoingIn([("Ship", new Spot(1, 0, 0), true), ("Ship 2", new Spot(9, 0, 0), false)], ["Ship|0.00|0.00|2.50", "Ship 2|1.00|0.00|0.00"]);
        TripJournal loaded = Journal();
        Assert.True(loaded.LoadFrom(Journal().Dump(notes)));
        IReadOnlyList<HeldOff> held = loaded.TakeHeld();
        Assert.Equal(["Ship|0.00|0.00|2.50"], held[0].GyrosOff!);
        Assert.False(held[0].GyrosOnly);
        Assert.Equal(["Ship 2|1.00|0.00|0.00"], held[1].GyrosOff!);
        Assert.True(held[1].GyrosOnly);     // its dampeners were off before, and stay off
    }

    /// <summary>A save of an older version, and every note on dampeners alone, says nothing of gyros: they are left as they are.</summary>
    [Fact]
    public void A_note_on_dampeners_alone_leaves_the_gyros_be()
    {
        string json = Journal().Dump([new HeldOff("Ship", new Spot(1, 0, 0))]);
        Assert.DoesNotContain("Gyros", json);
        TripJournal loaded = Journal();
        Assert.True(loaded.LoadFrom(json));
        HeldOff held = Assert.Single(loaded.TakeHeld());
        Assert.Null(held.GyrosOff);
        Assert.False(held.GyrosOnly);
    }

    /// <summary>With nothing held off, the save's journal is what it was before (an older version reads it the same), and so is one it wrote.</summary>
    [Fact]
    public void Nothing_held_writes_nothing_and_an_older_journal_still_reads()
    {
        TripJournal journal = Journal();
        journal.Record(1, new TripEnd(new Spot(1, 2, 3), new Spot(0, 0, -1), 80), 2);
        Assert.DoesNotContain("Held", journal.Dump());
        Assert.DoesNotContain("Held", journal.Dump([]));

        const string older = """{"NextLane":7,"Ends":{"6":{"Exit":{"X":1,"Y":2,"Z":3},"Axis":{"X":0,"Y":0,"Z":-1},"ExitSpeed":90,"GyrosOff":[],"Dampened":["Ship"],"Notes":null}}}""";
        TripJournal loaded = Journal();
        Assert.True(loaded.LoadFrom(older));
        Assert.Equal(7, loaded.NextLane);
        Assert.Equal(["Ship"], loaded.EndOf(6)!.Dampened!);
        Assert.Empty(loaded.TakeHeld());
    }

    /// <summary>A number with no word in JSON (not a number, infinity) once lost the whole journal from a save, and with it every ship then in a lane.</summary>
    [Fact]
    public void A_number_json_has_no_word_for_loses_nothing()
    {
        TripJournal journal = Journal();
        journal.Record(3, new TripEnd(new Spot(1, 2, 3), new Spot(0, 0, -1), double.NaN) { Notes = [Note(double.PositiveInfinity)] }, 4);
        string json = journal.Dump();
        TripJournal loaded = Journal();
        Assert.True(loaded.LoadFrom(json));
        Assert.True(double.IsNaN(loaded.EndOf(3)!.ExitSpeed));
        Assert.True(double.IsPositiveInfinity(loaded.EndOf(3)!.Notes![0].ExitSpeed));
        Assert.Equal(4, loaded.NextLane);
    }

    [Fact]
    public void The_side_file_keeps_such_numbers_too()
    {
        string file = Path.Combine(Path.GetTempPath(), $"wormhole-journal-{Guid.NewGuid():N}.json");
        try
        {
            new TripJournal(file).Record(2, new TripEnd(new Spot(1, 2, 3), new Spot(0, 0, -1), double.NegativeInfinity), 3);
            Assert.True(double.IsNegativeInfinity(TripJournal.Read(file).EndOf(2)!.ExitSpeed));
        }
        finally { File.Delete(file); }
    }

    /// <summary>Each note finds the nearest grid of its name that is near enough, and no grid is taken for two notes.</summary>
    [Fact]
    public void Each_held_grid_is_found_by_its_name_nearest_where_it_was()
    {
        HeldOff[] notes = [new("Hauler", new Spot(0, 0, 0)), new("Hauler", new Spot(40, 0, 0)), new("Scout", new Spot(500, 0, 0)), new("Lost", new Spot(0, 0, 0))];
        (string, Spot)[] grids =
        [
            ("Hauler", new Spot(38, 0, 0)),     // the second hauler, moved a little
            ("Scout", new Spot(500, 2000, 0)),  // a scout of that name, but far from where it was: not it
            ("Hauler", new Spot(1, 0, 0)),      // the first hauler
            ("Scout", new Spot(503, 0, 0)),     // the scout
            ("Lost ", new Spot(0, 0, 0)),       // another name
        ];
        int?[] found = HeldOff.Match(notes, grids);
        Assert.Equal([2, 0, 3, null], found);
    }

    [Fact]
    public void One_grid_is_never_taken_for_two_notes()
    {
        HeldOff[] notes = [new("Ship", new Spot(0, 0, 0)), new("Ship", new Spot(5, 0, 0))];
        int?[] found = HeldOff.Match(notes, [("Ship", new Spot(4, 0, 0))]);
        Assert.Equal([null, 0], found);     // the nearer note has it; the other finds none
        Assert.Equal([null], HeldOff.Match([new HeldOff("Ship", new Spot(0, 0, 0))], [("Ship", new Spot(HeldOff.Reach + 1, 0, 0))]));
    }
}
