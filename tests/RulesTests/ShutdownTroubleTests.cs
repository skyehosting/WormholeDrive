using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Everything that can happen in the very moment a tunnel is shut.</summary>
public class ShutdownTroubleTests
{
    [Fact]
    public void Half_in_at_the_press_isnt_taken_even_if_it_was_closing_already()
    {
        var closing = new EndMark();
        closing.Take(EndCause.Closed);
        Assert.False(closing.LeftToShut(closed: false, inside: 0, halfIn: false));   // nothing there any more
        Assert.True(closing.LeftToShut(closed: false, inside: 0, halfIn: true));     // before 0.9.0's last check it went in, into a tunnel already shut
        Assert.Equal(EndStep.DropOut, closing.Take(EndCause.Shut));
        Assert.True(closing.Dropped);                                                // what Boarding asks before it takes anybody
    }

    [Fact]
    public void A_drive_lost_in_the_same_moment_changes_nothing_either_way()
    {
        // The press first: the drive's loss finds it ended.
        var mark = new EndMark();
        Assert.Equal(EndStep.Close | EndStep.DropOut, mark.Take(EndCause.Shut));
        Assert.Equal(EndStep.Nothing, mark.Take(EndCause.Closed));
        // The loss first, two inside: they are on their way to the exit, and a press that still comes through drops them out, once.
        mark = new EndMark();
        Assert.Equal(EndStep.Close, mark.Take(EndCause.Closed));
        Assert.True(mark.LeftToShut(closed: true, inside: 2, halfIn: false));
        Assert.Equal(EndStep.DropOut, mark.Take(EndCause.Shut));
        Assert.False(mark.LeftToShut(closed: true, inside: 2, halfIn: true));
    }

    [Fact]
    public void Quickly_off_and_on_again_shuts_it_once_and_it_stays_shut()
    {
        var watch = new SwitchWatch();
        var mark = new EndMark();
        object block = new();
        int shut = 0;
        foreach (bool on in new[] { true, true, false, true, false, false, true })
            if (watch.WentOff(block, on) && mark.LeftToShut(closed: false, inside: 0, halfIn: false))
            {
                mark.Take(EndCause.Shut);
                shut++;
            }
        Assert.Equal(1, shut);
        Assert.True(mark.Closing);
        Assert.False(mark.LeftToShut(closed: false, inside: 0, halfIn: true));
    }

    [Fact]
    public void Both_ends_of_a_gate_switched_off_in_one_moment_shut_it_once()
    {
        var mark = new EndMark();
        List<EndStep> steps = [];
        foreach (bool _ in new[] { true, false }) // (each finds the other off already)
            if (mark.LeftToShut(closed: false, inside: 1, halfIn: false) && ShutdownRight.Shuts(Press.Switch, gate: true, otherWorks: false))
                steps.Add(mark.Take(ShutdownRight.DropsOut(Press.Switch, openToAll: false, own: false) ? EndCause.Shut : EndCause.Closed));
        Assert.Equal([EndStep.Close | EndStep.DropOut], steps);
    }

    [Theory]
    [InlineData(Press.Switch), InlineData(Press.Hotbar), InlineData(Press.Button)]
    public void A_stranger_at_a_drive_open_to_all_closes_it_and_its_owner_can_still_drop_them_out(Press stranger)
    {
        var mark = new EndMark();
        Assert.Equal(EndStep.Close, mark.Take(ShutdownRight.DropsOut(stranger, openToAll: true, own: false) ? EndCause.Shut : EndCause.Closed));
        Assert.True(mark.LeftToShut(closed: false, inside: 3, halfIn: false));
        Assert.Equal(EndStep.DropOut, mark.Take(ShutdownRight.DropsOut(Press.Button, openToAll: true, own: true) ? EndCause.Shut : EndCause.Closed));
    }

    [Fact]
    public void Two_presses_in_one_tick_drop_nobody_out_twice()
    {
        var mark = new EndMark();
        Assert.Equal(EndStep.Close | EndStep.DropOut, mark.Take(EndCause.Shut));
        Assert.False(mark.LeftToShut(closed: false, inside: 5, halfIn: false));
        Assert.Equal(EndStep.Nothing, mark.Take(EndCause.Shut));
    }

    /// <summary>A tunnel dug before the update, with one more in it since: the older note names nobody, and its ship arrives whatever is switched off.</summary>
    [Fact]
    public void An_older_note_beside_a_new_one_in_one_lane_is_left_as_it_was()
    {
        TripNote older = new(0, 20, 100, 0, 0, 105, 40, 3, -40, -24, false, new Vector3D(0, 0, 0), 105, 76, 2000, [], []);
        TripNote newer = older with { Entered = 4, Home = -153, Way = new Vector3D(0, 0, -1), Owners = ["a"] };
        TripJournal saved = Journal(), loaded = Journal();
        saved.Record(3, new TripEnd(new Vector3D(9, 9, 9), new Vector3D(0, 0, -1), 76) { Notes = [older, newer] }, 4);
        saved.Revise(3, newer, newer with { DropAt = new Vector3D(1, 2, 3), DropAxis = new Vector3D(0, 0, -1), DropWhy = DropWhy.Shut });
        Assert.True(loaded.LoadFrom(saved.Dump()));
        TripNote[] notes = loaded.EndOf(3)!.Notes!;
        var match = Resume.Match(notes, [older.Along(12), newer.Along(12)]);
        Assert.Equal([null, (Spot)new Vector3D(1, 2, 3)], match!.Select(m => m.Note.DropAt));
        Assert.Null(match![0].Note.Owners);
        Assert.Equal((Spot)new Vector3D(9, 9, 9), loaded.EndOf(3)!.WayOut().At);
    }

    private static TripJournal Journal() => new(Path.Combine(Path.GetTempPath(), "never-written.json"), eager: false);
}
