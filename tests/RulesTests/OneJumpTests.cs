using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class OneJumpTests
{
    private static readonly Vector3D Here = new(120_000, -3_000, 44_000), There = new(-9_800_000, 410_000, 2_600_000), Beside = new(60, -12, 75);

    [Fact]
    public void Flying_is_no_jump()
    {
        Assert.False(OneJump.Jumps(Here, Here));
        Assert.False(OneJump.Jumps(Here, Here + new Vector3D(5, 0, 0)));   // 300 m/s, a step
        Assert.False(OneJump.Jumps(Here, Here + new Vector3D(0, 0, 60))); // and after a picture that took long
    }

    [Fact]
    public void Going_in_and_coming_out_are()
    {
        Assert.True(OneJump.Jumps(Here, There));
        Assert.True(OneJump.Jumps(There, Here));
        Assert.True(OneJump.Jumps(Here, Here + new Vector3D(0, 2_000, 0)));
    }

    [Fact]
    public void One_whose_newest_place_is_still_by_the_near_end_has_no_word_yet()
    {
        Assert.False(OneJump.Knows(Here, There, Here + Beside));
        Assert.True(OneJump.Knows(Here, There, There + Beside));
    }

    [Fact]
    public void Two_that_undock_go_together_if_both_jump_and_stay_beside_each_other()
    {
        Vector3D turned = new(-75, 60, 12); // (they may come out turned)
        Assert.True(OneJump.Together(Here, There, Here + Beside, There + turned));
        Assert.False(OneJump.Together(Here, Here, Here + Beside, Here + Beside)); // no jump
        Assert.False(OneJump.Together(Here, There, Here + Beside, Here + Beside)); // one stays
        Assert.False(OneJump.Together(Here, Here, Here + Beside, There));
        Assert.False(OneJump.Together(Here, There, Here + Beside, There + new Vector3D(0, 5_000, 0))); // they part ways
    }

    /// <summary>All of them ask the same of each other, so they all wait and all go in the same step, whoever hears of it last.</summary>
    [Fact]
    public void They_go_in_the_same_step()
    {
        Vector3D[] at = [Here, Here + Beside, Here - Beside], next = [There, There + Beside, There - Beside];
        for (int heard = 0; heard < 8; heard++)
        {
            Vector3D[] newest = [.. at.Select((a, i) => (heard >> i & 1) == 1 ? next[i] : a)];
            bool[] goes = [.. at.Select((a, i) => OneJump.Jumps(a, newest[i]) && newest.All(n => OneJump.Knows(a, newest[i], n)))];
            Assert.True(goes.All(g => g == (heard == 7)), $"heard {heard}");
        }
    }
}
