using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class TunnelDetailTests
{
    private double _now;

    /// <summary>A stretch of frames; the card's time may go by how much is left out.</summary>
    private void Fly(TunnelDetail detail, double seconds, bool shown, Func<int, double> gpu)
    {
        for (double end = _now + seconds; _now < end;)
        {
            double ms = gpu(detail.LeftOut);
            _now += Math.Max(ms, 7) / 1000;
            detail.Frame(_now, ms, shown);
        }
    }

    [Fact]
    public void All_there_is_while_the_card_keeps_up()
    {
        var detail = new TunnelDetail();
        Fly(detail, 5, false, _ => 5.1);
        Fly(detail, 60, true, _ => 6.9);
        Assert.Equal(0, detail.LeftOut);
    }

    [Fact]
    public void Eases_down_in_small_slow_steps_no_further_than_it_must_and_stays_there()
    {
        var detail = new TunnelDetail();
        Fly(detail, 5, false, _ => 5.1);                       // (8.2 ms allowed)
        int before = 0;
        double steppedAt = double.NegativeInfinity;
        double Cost(int left)
        {
            Assert.InRange(left - before, 0, 1);
            if (left != before)
            {
                Assert.True(_now - steppedAt > 0.2, $"two steps within {_now - steppedAt:0.00} s");
                (before, steppedAt) = (left, _now);
            }
            return 10 - 0.1 * left;
        }
        Fly(detail, 60, true, Cost);
        Assert.InRange(detail.LeftOut, 18, 22);                // (as soon as it fits, and it doesn't go to and fro)
        int held = detail.LeftOut;
        Fly(detail, 60, true, Cost);
        Assert.Equal(held, detail.LeftOut);
    }

    [Fact]
    public void Comes_back_when_there_is_room_again()
    {
        var detail = new TunnelDetail();
        Fly(detail, 5, false, _ => 5.1);
        Fly(detail, 20, true, _ => 14);
        Assert.Equal(TunnelDetail.Most, detail.LeftOut);
        Fly(detail, 4, true, _ => 5);
        Assert.InRange(detail.LeftOut, 20, 28);                // (slower than it went)
        Fly(detail, 20, true, _ => 5);
        Assert.Equal(0, detail.LeftOut);
    }

    [Fact]
    public void One_slow_frame_or_a_game_that_is_slow_without_a_tunnel_changes_nothing()
    {
        var detail = new TunnelDetail();
        Fly(detail, 5, false, _ => 20);                        // (slow by itself: the tunnel may add a little)
        Fly(detail, 20, true, _ => 22);
        detail.Frame(_now += 0.02, 60, true);
        detail.Frame(_now += 0.02, double.NaN, true);
        Fly(detail, 5, true, _ => 22);
        Assert.Equal(0, detail.LeftOut);
    }

    [Theory]
    [InlineData(double.NaN, 16.67)]   // not known yet: 60 frames a second
    [InlineData(2, 7.14)]             // a fast card: never held above 140
    [InlineData(5.1, 8.16)]
    [InlineData(14, 16.67)]
    [InlineData(20, 23)]
    public void What_a_frame_may_take(double without, double allowed) => Assert.Equal(allowed, TunnelDetail.Allowed(without), 2);

    [Fact]
    public void The_setting_takes_the_three_in_any_case_and_an_update_brings_it_as_auto()
    {
        Assert.Equal("Auto", new EffectSettings().TunnelDetail);
        Assert.Equal(["High", "Low", "Auto", "Auto", "Auto"], new[] { "high", " LOW ", "auto", "nonsense", null }.Select(w => new EffectSettings { TunnelDetail = w! }.Sane().TunnelDetail));
    }

    [Fact]
    public void The_shader_is_told_it_with_the_web_and_the_style_and_takes_them_apart_exactly()
    {
        for (int left = 0; left <= TunnelDetail.Most; left++)
        {
            float told = TunnelRoute.Told(4.37f, true, left), steps = MathF.Floor(told / 32);
            Assert.Equal(left, steps);
            Assert.Equal(20.37f, told - 32 * steps, 0.0001);
        }
        Assert.Equal(TunnelRoute.Told(2f, false), TunnelRoute.Told(2f, false, 9)); // (Classic has no such thing)
    }
}
