using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class NextTryTests
{
    /// <summary>A world whose wormholes can't be started costs one try every ten seconds, not one every frame.</summary>
    [Fact]
    public void What_fails_every_time_is_tried_after_each_pause_only()
    {
        var next = new NextTry(10);
        int tries = 0;
        for (double now = 5; now < 35; now += 1 / 60.0)
            if (next.Due(now))
            {
                tries++;
                next.Failed(now);
            }
        Assert.Equal(3, tries);
    }

    [Fact]
    public void The_first_try_is_at_once() => Assert.True(new NextTry(10).Due(0));
}
