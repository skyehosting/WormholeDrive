using WormholeDrive.Rules;
using Xunit;

namespace RulesTests;

public class KeptMarkTests
{
    /// <summary>A teleport stays marked for a quarter of a second, and for enough steps where the world stutters.</summary>
    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(1 / 240.0)]
    [InlineData(0.2)]
    public void A_teleport_stays_marked_long_enough(double step)
    {
        var mark = new KeptMark(10);
        int marked = 0;
        while (mark.Step(10 + marked * step))
            marked++;
        Assert.True(marked >= KeptMark.Steps);
        Assert.True(marked * step >= KeptMark.Seconds - 1e-9);
        Assert.True(marked * step < Math.Max(KeptMark.Seconds, KeptMark.Steps * step) + 2 * step);
    }
}
