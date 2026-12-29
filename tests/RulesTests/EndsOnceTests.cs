using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Whatever ends a wormhole, and however many things do in one moment: everybody drops out once at most, and it closes once.</summary>
public class EndsOnceTests
{
    [Theory]
    [InlineData(EndCause.Closed, EndStep.Close)]
    [InlineData(EndCause.Shut, EndStep.Close | EndStep.DropOut)]
    [InlineData(EndCause.Collapsed, EndStep.Close | EndStep.DropOut | EndStep.BuildAgain)]
    public void The_first_cause_does_what_it_always_did(EndCause cause, EndStep all) => Assert.Equal(all, new EndMark().Take(cause));

    /// <summary>Each pair of causes in one tick, in both orders: the first decides, and what comes after adds nothing it shouldn't.</summary>
    [Theory]
    [InlineData(EndCause.Closed, EndCause.Closed, EndStep.Nothing)]
    [InlineData(EndCause.Closed, EndCause.Shut, EndStep.DropOut)]          // closed by hand, three still inside, then the switch: they drop out
    [InlineData(EndCause.Closed, EndCause.Collapsed, EndStep.DropOut)]     // a warhead in one that is falling shut; it was on its way out, so it stays gone
    [InlineData(EndCause.Shut, EndCause.Closed, EndStep.Nothing)]
    [InlineData(EndCause.Shut, EndCause.Shut, EndStep.Nothing)]
    [InlineData(EndCause.Shut, EndCause.Collapsed, EndStep.Nothing)]       // the switch and a warhead: dropped once, and it doesn't build itself again
    [InlineData(EndCause.Collapsed, EndCause.Closed, EndStep.Nothing)]
    [InlineData(EndCause.Collapsed, EndCause.Shut, EndStep.Nothing)]
    [InlineData(EndCause.Collapsed, EndCause.Collapsed, EndStep.Nothing)]
    public void The_second_cause_only_does_what_is_left(EndCause first, EndCause second, EndStep left)
    {
        var mark = new EndMark();
        mark.Take(first);
        Assert.Equal(left, mark.Take(second));
        Assert.True(mark.Closing);
        Assert.Equal(first != EndCause.Closed || second != EndCause.Closed, mark.Dropped);
        foreach (EndCause third in Enum.GetValues<EndCause>())
            Assert.False(mark.Dropped && mark.Take(third) != EndStep.Nothing);
    }

    [Fact]
    public void A_switch_counts_only_as_it_goes_from_on_to_off()
    {
        var watch = new SwitchWatch();
        object drive = new(), other = new();
        Assert.False(watch.WentOff(drive, on: false));      // off as the world was loaded: only noted
        Assert.False(watch.WentOff(drive, on: false));
        Assert.False(watch.WentOff(drive, on: true));
        Assert.True(watch.WentOff(drive, on: false));
        Assert.False(watch.WentOff(drive, on: false));      // once
        Assert.False(watch.WentOff(other, on: false));      // the same drive on a wreck is a new block to the game: its first look is no press
        Assert.False(watch.WentOff(drive, on: true));       // a quick off and on, each seen: one press each time it goes off
        Assert.True(watch.WentOff(drive, on: false));
    }
}
