using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The Military drive's blast blades: shut before the lights change, open again afterwards, never stuck.</summary>
public class BladeSnapTests
{
    private const double Whole = BladeSnap.Closes + BladeSnap.Stays + BladeSnap.Opens;

    [Fact]
    public void They_stand_open_while_nothing_changes()
    {
        var blades = new BladeSnap(Lamp.Ready);
        for (double t = 0; t < 10; t += 0.1)
            Assert.Equal(0, blades.Move(Lamp.Ready, t));
        Assert.Equal(Lamp.Ready, blades.Shown);
    }

    [Theory]
    [InlineData(1.0 / 144)]
    [InlineData(1.0 / 30)]
    [InlineData(0.31)]  // three pictures a second
    [InlineData(5.0)]   // hardly any
    public void The_lights_change_only_behind_shut_blades_and_these_open_again(double step)
    {
        var blades = new BladeSnap(Lamp.Ready);
        double before = 0, t = 100;
        for (; t < 130; t += step)
        {
            double shut = blades.Move(Lamp.Active, t);
            Assert.InRange(shut, 0, 1);
            if (blades.Shown == Lamp.Ready)
                Assert.True(shut >= before, "they go on shutting until the lights change");
            before = shut;
        }
        Assert.Equal(Lamp.Active, blades.Shown);
        Assert.Equal(0, blades.Move(Lamp.Active, t));
    }

    [Fact]
    public void They_are_shut_as_the_lights_change()
    {
        var blades = new BladeSnap(Lamp.Ready);
        for (double t = 0; blades.Shown == Lamp.Ready; t += 0.01)
            if (blades.Move(Lamp.Active, t) is var shut && blades.Shown == Lamp.Active)
                Assert.Equal(1, shut);
    }

    [Fact]
    public void A_change_on_the_way_is_not_lost()
    {
        var blades = new BladeSnap(Lamp.Active);
        blades.Move(Lamp.Recharging, 0);
        blades.Move(Lamp.Recharging, BladeSnap.Closes + 0.01);
        Assert.Equal(Lamp.Recharging, blades.Shown);
        double opening = BladeSnap.Closes + BladeSnap.Stays + 0.1;
        blades.Move(Lamp.Off, opening);
        Assert.Equal(Lamp.Recharging, blades.Shown); // (nobody sees the lights jump)
        Assert.Equal(0, blades.Move(Lamp.Off, Whole + 0.01), 3);
        blades.Move(Lamp.Off, Whole + 0.02 + BladeSnap.Closes);
        Assert.Equal(Lamp.Off, blades.Shown);
    }
}
