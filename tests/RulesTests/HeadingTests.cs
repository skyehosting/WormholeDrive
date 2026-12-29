using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class HeadingTests
{
    private static readonly double[] Frames = [1 / 60.0, 1 / 30.0, 0.021, 0.0071, 0.083, 1 / 144.0];

    [Theory]
    [InlineData(0, 20, 100, -5, 4), InlineData(50, -30, 90, 0, 3), InlineData(0, 0, 10, 40, 2.5)]
    public void It_is_at_the_meeting_in_time_and_goes_with_it_however_long_the_frames_are(double at, double speed, double there, double speedThere, double time)
    {
        var h = new Heading(at, speed);
        double now = 0;
        bool arrived = false;
        for (int i = 0; now < time + 0.5; i++)
        {
            double dt = Frames[i % Frames.Length];
            now += dt;
            // (As FlownShip.Go has it: how long there still is at the frame's end, and where the meeting is then.)
            double wait = Math.Max(0, time - now);
            h = h.Step(dt, wait + dt, there + speedThere * (now + wait - time), speedThere, 1000, out arrived);
        }
        Assert.True(arrived);
        Assert.Equal(speedThere, h.Speed, 6);
        Assert.InRange(h.At - (there + speedThere * (now - time)), -1e-6, 1e-6);
    }

    [Fact]
    public void Neither_its_place_nor_its_speed_jumps_when_the_meeting_does()
    {
        var h = new Heading(0, 0);
        var chance = new Random(3);
        double there = 50, wait = 2, left = 2;
        for (int i = 0; i < 4000; i++)
        {
            double dt = Frames[i % Frames.Length];
            if (i % 37 == 0)
                (there, wait, left) = (600 * chance.NextDouble() - 300, 3 * chance.NextDouble(), 0);
            Heading was = h;
            h = h.Step(dt, wait + dt, there, 20 * (chance.NextDouble() - 0.5), Heading.Hardest, out _);
            wait = Math.Max(0, wait - dt);
            Assert.True(Math.Abs(h.Speed - was.Speed) <= (Heading.Hardest + 1) * dt + 0.06, $"{was} to {h} in {dt}");
            Assert.True(Math.Abs(h.At - was.At - was.Speed * dt) <= Heading.Hardest * dt * dt + 0.02, $"{was} to {h} in {dt}");
        }
    }

    [Fact]
    public void Too_far_for_the_time_it_has_and_it_gets_there_later()
    {
        var h = new Heading(0, 0);
        double now = 0, there = 1000;
        for (; now < 20 && Math.Abs(h.At - there) > 0.05; now += 1 / 60.0)
            h = h.Step(1 / 60.0, Math.Max(0, 1 - now), there, 0, 60, out _);
        Assert.InRange(now, Math.Sqrt(4 * there / 60.0), 13); // (a cubic from rest to rest takes the root of 6 gaps by the push)
    }

    [Fact]
    public void It_never_goes_into_what_is_ahead_of_it_and_brakes_no_harder_than_it_has_to()
    {
        var h = new Heading(0, 60);
        var edge = new Heading(80, 0);
        for (int i = 0; i < 600; i++)
        {
            double dt = Frames[i % 5];
            Heading was = h, free = h.Towards(60, Heading.Hardest, dt);
            h = free.Keep(was, edge, edge, -1, dt);
            Assert.True(h.At <= edge.At + 1e-9);
            Assert.True(was.Speed - h.Speed <= 200 * dt + 1e-9, $"braked by {(was.Speed - h.Speed) / dt:0}");
        }
        Assert.InRange(edge.At - h.At, 0, 1);
    }

    [Fact]
    public void Whatever_it_is_given_it_comes_to_an_end()
    {
        foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            new Heading(0, 0).Step(1 / 60.0, 1, bad, 0, 60, out _);
            new Heading(bad, 0).Step(1 / 60.0, 1, 0, 0, 60, out _);
            new Heading(0, bad).Step(1 / 60.0, bad, 0, bad, 60, out _);
        }
    }
}
