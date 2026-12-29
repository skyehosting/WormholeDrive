using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;
using Xunit.Abstractions;

namespace WormholeDrive.Tests;

/// <summary>Who notices an opening, and when they learn where a ship came out.</summary>
public class SignatureHearingTests(ITestOutputHelper say)
{
    private static readonly Func<bool> Works = () => true, Broken = () => false;
    private static readonly Func<bool> NotAsked = () => throw new InvalidOperationException("The antenna was asked for nothing.");

    [Fact]
    public void A_drive_that_works_an_antenna_that_works_and_near_enough()
    {
        Vector3D here = new(1e6, 2e6, -3e6);
        Vector3D At(double metres) => here + new Vector3D(0, metres, 0);
        Assert.True(Ear.Hears(true, 500, here, At(499_999), Works));
        Assert.False(Ear.Hears(true, 500, here, At(500_001), NotAsked));
        Assert.False(Ear.Hears(false, 500, here, At(10), NotAsked));      // switched off to rest its core: deaf
        Assert.False(Ear.Hears(true, 500, here, At(10), Broken));
        Assert.False(Ear.Hears(true, 0, here, At(10), NotAsked));         // a station drive on a ship reaches nothing
    }

    [Fact]
    public void Ships_on_their_way_hear_nothing_however_far_they_reach()
    {
        foreach (int lane in new[] { 0, 17, TransitLanes.Capacity - 1 })
        {
            Vector3D there = TransitLanes.PositionOf(lane) + new Vector3D(0, 0, 60_000);
            Assert.False(Ear.Hears(true, 100_000, there, Vector3D.Zero, NotAsked));
            Assert.True(Ear.Hears(true, 100_000, new Vector3D(0, 0, 8e6), Vector3D.Zero, Works));
        }
    }

    [Fact]
    public void Every_drive_is_asked_once_about_every_opening_and_never_too_many_in_a_tick()
    {
        var ears = new Ears<int>();
        int[] drives = Enumerable.Range(0, 100).ToArray();
        for (int i = 0; i < 10; i++)
            ears.Ask(new OpeningMark($"t:{i}", i, "", default, 50), drives);
        ears.Ask(new OpeningMark("t:none", 99, "", default, 50), []);
        var asked = new List<(long, int)>();
        int ticks = 0;
        for (; !ears.Idle; ticks++)
        {
            int before = asked.Count;
            asked.AddRange(ears.Turn().Select(t => (t.Opening.Number, t.Drive)));
            Assert.InRange(asked.Count - before, 1, Ears<int>.EachTick);
        }
        Assert.Equal(40, ticks);                                          // two thirds of a second for ten openings and a hundred drives
        Assert.Equal(1000, asked.Distinct().Count());
        Assert.Empty(ears.Turn());
    }

    [Fact]
    public void An_exit_is_told_a_while_after_the_first_ship_is_out_and_never_if_none_came()
    {
        var exits = new ExitsUntold(new SignatureShelf());
        OpeningMark used = new("t:1", 1, "KV-12", default, 50), unused = new("t:2", 2, "MR-07", default, 50);
        exits.Open(used, "a");
        exits.Open(unused, "b");
        exits.Hear(1, "cole");
        exits.Hear(1, "cole");
        exits.Hear(2, "cole");
        Assert.Empty(exits.Pass(300));                                    // it stands open, and nobody has come yet
        exits.CameOut(1, new Vector3D(5, 0, 0), 90);
        Assert.Empty(exits.Pass(60));
        exits.CameOut(1, default, 90);                                    // the second ship doesn't start it anew
        Assert.Empty(exits.Pass(29));
        exits.Gone(1);
        exits.Gone(2);
        UntoldExit told = Assert.Single(exits.Pass(2));
        Assert.Equal((1, new Spot(5, 0, 0), 1), (told.Opening!.Number, told.Opening.At, told.Heard.Count));
        Assert.Empty(exits.Pass(1e5));
        exits.CameOut(1, default, 90);                                    // a late one: it has been told already
        Assert.Empty(exits.Pass(100));
    }

    [Fact]
    public void Without_a_delay_it_is_told_at_once()
    {
        var exits = new ExitsUntold(new SignatureShelf());
        exits.Open(new OpeningMark("t:1", 1, "", default, 50), "a");
        exits.CameOut(1, default, 0);
        Assert.Single(exits.Pass(0.02));
    }

    [Fact]
    public void An_exit_from_before_a_restart_waits_for_its_ship_and_one_that_never_comes_back_is_cleared_away()
    {
        var shelf = new SignatureShelf();
        OpeningMark a = new("t:1", 1, "", default, 50);
        var before = new ExitsUntold(shelf);
        before.Open(a, "a");
        before.Open(a with { Number = 2 }, "b");
        before.Hear(1, "cole");
        var after = new ExitsUntold(shelf);
        after.Open(a, "a");                                               // the trip goes on: its exit stands again
        after.Pass(5 * 3600);
        Assert.Equal([1L], shelf.Untold.Select(u => u.Opening!.Number));
        after.CameOut(1, default, 90);
        Assert.Equal("cole", Assert.Single(after.Pass(91)).Heard.Single());
    }

    /// <summary>The chase as the plan has it (4b), with the plugin's own rules: with the delay as it comes, prey that has coolant gets away.</summary>
    [Fact]
    public void Prey_that_cools_and_stays_alert_gets_away()
    {
        WormholeConfig rules = new WormholeConfig().For(DriveSize.Large);
        const double fliesIn = 4, reacts = 8;
        foreach (double km in new[] { 100.0, 500, 1000, 2000 })
        {
            double Trip(double far) => MouthCycle.ShipOpeningSeconds + fliesIn + rules.TripSeconds(far);
            double heat = new CoreHeat(rules).Opened(km, 50).Degrees, spent = Math.Max(0, Trip(km) - MouthCycle.ShipOpeningSeconds);
            double isOut = Trip(km), leaves = Math.Max(isOut, MouthCycle.ShipOpeningSeconds + heat / rules.Drive.CoolingPerSecond) + fliesIn + MouthCycle.ShipOpeningSeconds;
            double told = isOut + rules.SignatureExitDelaySeconds, there = told + reacts + Trip(100);
            say.WriteLine($"{km,5:0} km: out after {isOut:0} s, gone again after about {leaves:0} s, the hunter is there after {there:0} s ({spent:0} s of it under way).");
            Assert.True(leaves < there, $"{km} km: the hunter is there {leaves - there:0} s before it can leave");
        }
    }
}
