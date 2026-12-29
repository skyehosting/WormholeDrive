using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class ShockWaveTests
{
    [Fact]
    public void The_wave_runs_out_after_the_mouth_is_gone_and_dies_away() =>
        Assert.Equal((null, 0.25, ShockWave.Furthest, null), (ShockWave.Front(1.99), ShockWave.Front(2.0001) is { } a ? Math.Round(a, 2) : (double?)null, ShockWave.Front(2 + ShockWave.Span) is { } b ? Math.Round(b, 6) : (double?)null, ShockWave.Front(2 + ShockWave.Span + 0.01)));

    [Fact]
    public void Someone_is_hit_once_as_the_front_goes_by()
    {
        int hits = 0;
        double last = 1.9;
        for (double stage = 1.9; stage < 2.5; stage += 0.002)
        {
            if (ShockWave.Hits(last, stage, 3.0) is { } strength)
            {
                hits++;
                Assert.InRange(strength, 0.2, 1);
            }
            last = stage;
        }
        Assert.Equal(1, hits);
        Assert.Null(ShockWave.Hits(2.0, 2 + ShockWave.Span, ShockWave.Furthest + 1)); // beyond where it reaches
    }

    /// <summary>
    /// The light it throws on what is round it dies away with the flash of the shut, within about a second, and never goes at once: in steps
    /// of the world, for a mouth's whole life and for the burst where a ship steered out.
    /// </summary>
    [Theory]
    [InlineData(MouthCycle.ShipOpeningSeconds, 27, MouthCycle.ShipClosingSeconds, 0.3), InlineData(0.15, 1, 1.2, 1)]
    public void Its_light_dies_away_after_the_shut(double opens, double closesAt, double closing, double most)
    {
        var mouth = new MouthCycle(50, opens, closesAt, closing);
        double last = 0;
        for (double age = 0; !mouth.Gone(age); age += 1 / 60.0)
        {
            double stage = mouth.ShownStage(age), now = MouthCycle.Shine(stage);
            if (stage <= 2)
                Assert.Equal((1 + 3 * MouthCycle.Flare(stage)) * (1 - 0.5 * MouthCycle.Dark(stage)), now, 12);  // as it always was
            else
                Assert.InRange(last - now, 0, most);                        // less with each step (most of it at first, while the pinch's own flash still falls)
            if (age > mouth.EndsAt + 0.11 * closing)
                Assert.Equal(0, now);                                       // and out, long before its last ripple is
            last = now;
        }
        Assert.True(MouthCycle.Shine(2 + 0.3 / MouthCycle.ShipClosingSeconds) > 0.3);  // 0.3 s after the shut of an ordinary one there is a good glow still
        Assert.Equal(1 + 3 * 0.4, MouthCycle.Shine(1.5, bolt: 0.4), 9);
    }

    [Fact]
    public void It_hits_harder_close_to_the_ring() =>
        Assert.True(ShockWave.Hits(2.0, 2.05, 1.0) > ShockWave.Hits(2.2, 2.32, 6.0));
}
