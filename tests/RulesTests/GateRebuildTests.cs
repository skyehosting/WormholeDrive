using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>A gate between two players' stations, after a warhead.</summary>
public class GateRebuildTests
{
    private static readonly GateEnd Fine = new("Alpha Base", There: true, SwitchedOn: true, Working: true, Elsewhere: false, Free: true), Other = Fine with { Station = "Beta Base" };

    [Fact]
    public void It_stands_again_when_its_time_has_come()
    {
        Assert.Equal(GateStep.Wait, GateAgain.Next(-0.1, Fine, Other, out _));
        Assert.Equal(GateStep.Link, GateAgain.Next(0, Fine, Other, out string why));
        Assert.Equal("", why);
    }

    public static TheoryData<GateEnd, string> Troubles => new()
    {
        { Fine with { Working = false }, "Alpha Base has no power, or its generator is damaged" },
        { Fine with { SwitchedOn = false, Working = false }, "the generator of Alpha Base is switched off" },
        { Fine with { There = false }, "the generator of Alpha Base is gone" },
        { Fine with { Free = false }, "another wormhole stands at Alpha Base" },
    };

    /// <summary>What may pass is waited for, a minute; then it is given up, and both are told why.</summary>
    [Theory, MemberData(nameof(Troubles))]
    public void What_may_pass_is_waited_for_a_minute(GateEnd end, string trouble)
    {
        foreach ((GateEnd a, GateEnd b) in new[] { (end, Other), (Other, end) })
        {
            Assert.Equal(GateStep.Wait, GateAgain.Next(59, a, b, out _));
            Assert.Equal(GateStep.GiveUp, GateAgain.Next(60, a, b, out string why));
            Assert.Equal($"The gate couldn't build itself again: {trouble}. Link it again.", why);
        }
        Assert.Equal(GateStep.Link, GateAgain.Next(30, Fine, Other, out _));    // the power is back
    }

    [Fact]
    public void One_that_has_linked_elsewhere_is_given_up_at_once()
    {
        GateEnd gone = Fine with { Elsewhere = true };
        Assert.Equal(GateStep.GiveUp, GateAgain.Next(0, gone, Other, out string why));
        Assert.Contains("Alpha Base is linked to another station now", why);
        Assert.Equal(GateStep.GiveUp, GateAgain.Next(0, Other with { Working = false }, gone, out why));
        Assert.Contains("Alpha Base is linked to another station now", why);
        Assert.Equal(GateStep.Wait, GateAgain.Next(-1, gone, Other, out _));
    }
}
