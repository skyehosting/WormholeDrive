using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Client;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;
using Xunit.Abstractions;

namespace WormholeDrive.Tests;

/// <summary>
/// The Citizen walls go by evenly however many pictures there are to a step of the world (<see cref="RunOn"/>, <see cref="PictureClock"/>): whole
/// trips through the plugin's own ride code, asked once a step as the game asks it, and drawn at another pace as the game draws it, read back the way the
/// shader reads it. (In one collection with <see cref="RideTests"/>: it reads the tunnel the ride last made.)
/// </summary>
[Collection("Ride")]
public class RunOnTests(ITestOutputHelper output)
{
    private const double Radius = 60, Seconds = 60, Begun = 12345.678; // (Begun: what the picture's clock says as the world begins)
    private static readonly Vector3D Way = new(0, 0, -1);

    /// <summary>
    /// One picture: when it was drawn, by its own clock, where along the whole route the eye is in it, in radii, and where it should be: 6 radii a
    /// second, and what the tunnel itself is let past the ship meanwhile, so that it comes to its exit (<see cref="Flight.At"/>; some 0.4 a second here, which still comes with the world's steps).
    /// </summary>
    private readonly record struct Picture(double Time, double Eye, double Should);

    /// <summary>How the game runs. <paramref name="World"/>: when each step is taken; <paramref name="Clock"/>: what the world's clock says then.</summary>
    private sealed record Run(List<double> World, List<double> Clock, List<double> Pictures);

    private static double Normal(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

    /// <summary>Evenly, or as pictures come: some 8% to and fro, and one in a hundred takes 1.8 times as long.</summary>
    private static List<double> Times(double perSecond, bool uneven)
    {
        var random = new Random(5);
        var all = new List<double>();
        for (double t = -20.0031; t < Seconds; t += (!uneven ? 1 : random.NextDouble() < 0.01 ? 1.8 : Math.Clamp(1 + 0.08 * Normal(random), 0.6, 1.6)) / perSecond)
            all.Add(t);
        return all;
    }

    private static Run Evenly(double perSecond, bool uneven)
    {
        var random = new Random(7);
        List<double> clock = Enumerable.Range(-20 * 60, (int)(20 + Seconds) * 60).Select(i => i / 60.0).ToList();
        return new Run(clock.Select(t => t + (uneven ? 0.004 * random.NextDouble() : 0)).ToList(), clock, Times(perSecond, uneven));
    }

    /// <summary>A trip as it is seen. <paramref name="runs"/>: with the walls run on by the picture's clock; else as it was, by the world's steps alone.</summary>
    private static List<Picture> Fly(Run run, bool runs, bool flies = false)
    {
        const double half = 20, speed = 60;
        double deep = half + Doorway.Deep(Radius);
        MouthView entrance = new(new Vector3D(1e6, 2e5, -3e5), Way, Radius), exit = new(new Vector3D(1e6, 2e5, -13e5), Way, Radius);
        MouthView? Mouths(long id) => id == 1 ? entrance : id == 2 ? exit : null;
        var ride = new RideView(new FieldMaterial { Citizen = true }, new SoundBoard(), null, 1f);
        TunnelView tunnel = TunnelView.Last!;
        Vector3D lane = TransitLanes.PositionOf(7), aboard = Way * -4 + new Vector3D(0, 3, 0);
        var clock = new PictureClock();
        var flight = new Flight(Seconds, Radius, deep, deep, speed, speed);
        var pictures = new List<Picture>();
        Vector3D eye = default;
        int k = 0;
        for (int n = 0; n < run.World.Count; n++)
        {
            double t = run.Clock[n];
            // (All pictures begun before this step show the last one; the clock as it can be read now is that of the last of them.)
            for (; k < run.Pictures.Count && run.Pictures[k] < run.World[n]; k++)
                if (t > 0.1)
                    pictures.Add(Seen(run.Pictures[k]));
            double shown = clock.At(500 + t, k > 0 ? Begun + run.Pictures[k - 1] : double.NaN);
            if (t < 0)
                continue;
            if (t < 1e-9)
            {
                ride.Board(new BoardingNews(1, half, true));
                ride.Tick(500 - 0.02, entrance.Stands + Way * deep + aboard, Mouths, out _);
                ride.Begin(new RideNews(9, 7, Way, 1, 2, -Way * deep, deep, Radius, Radius, speed, speed, 1000, Seconds, 0) { Flies = flies });
            }
            ride.PictureTime = runs ? shown : double.NaN;
            Vector3D ship = lane + Way * (100 * t);
            ride.Tick(500 + t, ship + aboard, Mouths, out _, new Pose(ship, Quaternion.Identity));
            eye = ship + aboard;
        }
        return pictures;

        Picture Seen(double at)
        {
            // As WormholePixel.hlsl has it.
            double path = (tunnel.State & 0x3FFFF) / TunnelRoute.PathSteps, gas = tunnel.Anchor is TunnelAnchor.Entrance or TunnelAnchor.Exit ? tunnel.Held : 0;
            if (tunnel.RunsOn is { } told)
                path += Math.Clamp(Math.IEEERemainder((Begun + at) % 3600 * 6 + told - path, 21600), -1, 1.5);
            return new Picture(at, path + (tunnel.At - eye).Z / tunnel.Size + gas, 6 * at - flight.At(at, 0, tunnel.Size).Origin(tunnel.Size) / tunnel.Size);
        }
    }
    
    /// <summary>What a move along the way is, beside the eye and so many radii off, on a screen 2560 wide in the game's own field of view.</summary>
    private static double Pixels(double move, double away = 2.5) => 720 / Math.Tan(0.61) * move / away;

    /// <summary>How far each picture's walls are from even motion since the last one, in radii, on the open way (the ends far off, where the walls are all Citizen's).</summary>
    private static List<double> Uneven(List<Picture> seen, double from = 20, double to = 40) =>
        seen.Zip(seen.Skip(1)).Where(p => p.First.Time > from && p.Second.Time < to).Select(p => p.Second.Eye - p.First.Eye - (p.Second.Should - p.First.Should)).ToList();

    private static double Rms(List<double> all) => Math.Sqrt(all.Average(x => x * x));

    [Theory]
    [InlineData(45), InlineData(60), InlineData(100), InlineData(144)]
    public void The_walls_go_by_evenly_at_any_pace_of_pictures(double perSecond)
    {
        foreach (bool uneven in new[] { false, true })
        {
            Run run = Evenly(perSecond, uneven);
            List<double> was = Uneven(Fly(run, runs: false)), now = Uneven(Fly(run, runs: true));
            output.WriteLine($"{perSecond} pictures a second{(uneven ? ", unevenly" : "")}: a wall 2.5 radii beside goes {Pixels(6 / perSecond):0} px a picture, off by {Pixels(Rms(was)):0.0} px rms, "
                + $"{Pixels(was.Max(Math.Abs)):0.0} at the most before; {Pixels(Rms(now)):0.00} and {Pixels(now.Max(Math.Abs)):0.00} now");
            Assert.True(Pixels(Rms(now)) < 1.5 && Pixels(now.Max(Math.Abs)) < 6, $"{Pixels(Rms(now)):0.00} px rms, {Pixels(now.Max(Math.Abs)):0.00} at the most");
            if (perSecond != 60 || uneven)
                Assert.True(Pixels(Rms(was)) > 10, "the steps can't be seen by this");
        }
    }

    /// <summary>The walls are told anew hardly ever while both clocks keep step.</summary>
    [Fact]
    public void It_is_hardly_ever_told_anew()
    {
        var clock = new PictureClock();
        var runs = new RunOn();
        int told = 0;
        float? last = null;
        for (int n = 0; n < 120 * 60; n++)
        {
            double t = n / 60.0, read = Begun + Math.Floor(t * 97) / 97;
            double? left = runs.LeftOut(6 * t, clock.At(t, read));
            Assert.InRange(left!.Value, -1 / 32.0, 1 / 32.0);
            if (runs.Told != last)
                (last, told) = (runs.Told, told + 1);
        }
        Assert.InRange(told, 1, 6);
        Assert.Null(runs.LeftOut(12, double.NaN));
        Assert.Null(runs.Told);
    }

    /// <summary>In the material it can't be taken for what stands there otherwise, wherever a trip is, and comes back finely enough.</summary>
    [Fact]
    public void It_stands_clear_of_everything_else_in_the_material()
    {
        Assert.Equal(2f, RunOn.InMaterial(null, 2f));
        for (double run = -RunOn.Hour / 2; run <= RunOn.Hour / 2; run += 17.123)
        {
            float there = RunOn.InMaterial((float)run, 2f);
            Assert.True(there > 1000);
            Assert.InRange(there - RunOn.Above - run, -0.002, 0.002);
        }
    }

    /// <summary>
    /// A world that can't keep up (four steps in the time of five): the walls go more slowly, as the world does, but evenly. A world that stands: so do
    /// the walls, a moment on. And one that lost half a second, or a picture's clock that did: nothing jumps by more than the walls run on.
    /// </summary>
    [Fact]
    public void A_world_out_of_step_is_followed()
    {
        List<double> clock = Enumerable.Range(-20 * 60, 80 * 60).Select(i => i / 60.0).ToList(), pictures = Times(100, true);
        var slow = new Run(clock.Select(t => t * 1.25 + 5).ToList(), clock, pictures);
        List<Picture> seen = Fly(slow, runs: true).Where(p => p.Time is > 30 and < 50).ToList();
        double pace = (seen[^1].Eye - seen[0].Eye) / (seen[^1].Time - seen[0].Time);
        double asked = (seen[^1].Should - seen[0].Should) / (seen[^1].Time - seen[0].Time) / 1.25;
        Assert.InRange(pace, 0.98 * asked, 1.02 * asked);
        List<double> off = seen.Zip(seen.Skip(1)).Select(p => p.Second.Eye - p.First.Eye - pace * (p.Second.Time - p.First.Time)).ToList();
        output.WriteLine($"a world at four fifths: {Pixels(Rms(off)):0.00} px rms off (told anew with nearly each step)");
        Assert.True(Pixels(Rms(off)) < 8, $"{Pixels(Rms(off)):0.00} px rms");

        var stands = new Run(clock.Select(t => t < 30 ? t : t + 5).ToList(), clock, pictures);
        List<Picture> still = Fly(stands, runs: true);
        double at = still.Last(p => p.Time < 30).Eye;
        Assert.All(still.Where(p => p.Time is > 30.4 and < 35), p => Assert.InRange(p.Eye - at, 0, 1.6));
        Assert.True(still.Where(p => p.Time is > 30.4 and < 35).Max(p => p.Eye) - still.Where(p => p.Time is > 30.4 and < 35).Min(p => p.Eye) < 1e-9, "it stands");

        var stumbles = new Run(clock.Select(t => t < 30 ? t : t + 0.3).ToList(), clock, pictures);
        Assert.All(Uneven(Fly(stumbles, runs: true)), x => Assert.InRange(x, -1.6, 0.2));
        Assert.True(Pixels(Rms(Uneven(Fly(stumbles, runs: true), 40, 45))) < 1, "all is even again ten seconds later");
    }

    /// <summary>A ship that flies the tunnel itself is flown by the world's steps, and its walls stand by them.</summary>
    [Fact]
    public void A_ship_that_flies_the_tunnel_itself_keeps_the_worlds_steps()
    {
        Run run = Evenly(60, false);
        Assert.Equal(Fly(run, runs: false, flies: true), Fly(run, runs: true, flies: true));
    }
}
