using WormholeDrive.Rules;
using Xunit;

public class PaceTests
{
    /// <summary>A slider dragged for two seconds at 60 steps a second, as the server takes it (WormholeServer.UpdateDrive).</summary>
    [Fact]
    public void A_dragged_slider_is_told_ten_times_a_second_and_its_last_place_always()
    {
        var pace = new Pace(0.1);
        var told = new List<(double At, int Value)>();
        (bool wanted, int value) = (false, 0);
        for (int step = 0; step < 180; step++)
        {
            double now = step / 60.0;
            if (step <= 120)
                (wanted, value) = (true, step);
            if (wanted && pace.Allows(now))
            {
                wanted = false;
                told.Add((now, value));
            }
        }
        Assert.Equal((0, 0), told[0]); // at once
        Assert.Equal(120, told[^1].Value);
        Assert.InRange(told[^1].At, 2.0, 2.11);
        Assert.InRange(told.Count, 15, 22);
        Assert.All(told.Zip(told.Skip(1)), t => Assert.InRange(t.Second.At - t.First.At, 0.0999, 0.12));
    }

    [Fact]
    public void It_goes_on_in_another_world_whose_clock_begins_again()
    {
        var pace = new Pace(0.1);
        Assert.True(pace.Allows(5000));
        Assert.True(pace.Allows(0));
        Assert.False(pace.Allows(0.05));
    }

    [Fact]
    public void A_pick_of_a_sensible_length_is_taken_and_a_listed_one_always()
    {
        string endless = new('x', 100_000);
        Assert.True(StationList.Takes(null, []));
        Assert.True(StationList.Takes("Drive on Base (12 km)", [])); // (gone from the list meanwhile)
        Assert.False(StationList.Takes(endless, ["Drive on Base (12 km)"]));
        Assert.True(StationList.Takes(endless, [endless]));
    }
}
