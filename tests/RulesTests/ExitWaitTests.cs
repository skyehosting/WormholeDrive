using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace RulesTests;

public class ExitWaitTests
{
    private const double Tick = 1 / 60.0;

    /// <summary>Whose turn it is comes out as fast as it flew up to the exit.</summary>
    [Fact]
    public void Nobody_ahead_no_change_of_speed()
    {
        var wait = new ExitWait();
        for (int i = 0; i < 60; i++)
            Assert.Equal(1, wait.Step(i * Tick, until: 0));
    }

    /// <summary>One that waits goes on with the others, and is back at the speed it comes out with when its turn comes: never a leap.</summary>
    [Theory]
    [InlineData(0.2)]
    [InlineData(0.7)]
    [InlineData(1.1)]
    [InlineData(5)]
    public void Waits_and_leaves_without_a_leap(double turn)
    {
        var wait = new ExitWait();
        double was = 1, least = 1;
        for (int i = 0; i * Tick < turn; i++)
        {
            double share = wait.Step(i * Tick, turn - i * Tick);
            Assert.InRange(Math.Abs(share - was), 0, Tick / ExitWait.Change + 1e-9);
            (was, least) = (share, Math.Min(least, share));
        }
        Assert.InRange(was, 1 - 2 * Tick / ExitWait.Change, 1);
        Assert.True(turn < 2 || least == 0, "it goes as fast as the others in between");
    }

    /// <summary>The exit says when it is a ship's turn before it is.</summary>
    [Fact]
    public void The_exit_knows_the_turn_ahead()
    {
        var exits = new ExitQueue();
        Outbound Ship(double takenIn) => new(Vector3D.Zero, 5, 20, 60, 60, 0) { TakenIn = takenIn };
        exits.Leaves(7, 1, Ship(0), now: 100);
        Assert.InRange(exits.Until(7, 2, Ship(1), 100.5), 1.4, 1.6); // (a second out of the opening, and one more)
        Assert.False(exits.Turn(7, 2, Ship(1), 100.5));
        Assert.True(double.IsInfinity(exits.Until(7, 3, Ship(2), 100.5)), "one waits before it");
        Assert.InRange(exits.Until(7, 2, Ship(1), 101.9), 0, 0.11);
        for (double now = 100.5; now < 103; now += Tick)
            Assert.Equal(exits.Turn(7, 2, Ship(1), now), exits.Until(7, 2, Ship(1), now) <= 0);
        Assert.Equal(0, exits.Until(8, 2, Ship(1), 100.5));
    }
}
