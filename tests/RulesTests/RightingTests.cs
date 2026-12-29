using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class RightingTests
{
    private static readonly Quaternion Way = Flying.Frame(Vector3D.Normalize(new Vector3D(0.4, 0.2, -1)));
    private static Vector3 Ahead => Vector3.Transform(Vector3.Forward, Way);
    private static Quaternion Any(Random random) => Quaternion.Normalize(new Quaternion((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f));
    private static double Angle(Vector3 a, Vector3 b) => Math.Acos(Math.Clamp(Vector3.Dot(a, b), -1, 1)) * 180 / Math.PI;

    /// <summary>However they flew in, and in whichever of the ships docked together the pilot sits: at the end that pilot looks ahead.</summary>
    [Fact]
    public void Whoever_flies_them_looks_ahead_in_the_end()
    {
        var random = new Random(5);
        for (int i = 0; i < 500; i++)
        {
            Quaternion entered = Any(random), seat = Any(random);
            Righting righting = Righting.Plan(entered, Way, seat, 1, 34, _ => 10, 100);
            Assert.True(Angle(Vector3.Transform(Vector3.Forward, Quaternion.Normalize(righting.Straight * seat)), Ahead) < 0.1, $"no. {i}");
            Assert.InRange(righting.From + righting.Seconds, 0, 34);
            Assert.True(Angle(Vector3.Transform(Vector3.Forward, Quaternion.Normalize(righting.At(34) * seat)), Ahead) < 0.1, $"no. {i}, by the end of the trip");
            Assert.True(1 - Math.Abs(Quaternion.Dot(righting.At(1), entered)) < 1e-5, "it leaps as it begins");
        }
    }

    /// <summary>Sideways or tail first: round it goes, and nobody ends up on their head.</summary>
    [Theory]
    [InlineData(30), InlineData(89), InlineData(120), InlineData(179), InlineData(180), InlineData(-150)]
    public void What_is_up_for_the_pilot_stays_up_as_they_are_turned_round(float degrees)
    {
        foreach (float rolled in new[] { 0f, 1.2f, MathF.PI })
        {
            Quaternion level = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Ahead, rolled) * Way);
            Vector3 up = Vector3.Transform(Vector3.Up, level);
            Quaternion entered = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(up, degrees * MathF.PI / 180) * level);
            Righting righting = Righting.Plan(entered, Way, Quaternion.Identity, 1, 34, _ => 10, 100);
            Assert.Equal(Math.Abs(degrees), righting.Angle, 1);
            for (double t = 0; t < 34; t += 0.5)
                Assert.True(Angle(Vector3.Transform(Vector3.Up, righting.At(t)), up) < 0.5, $"{t} s");
        }
    }

    /// <summary>No faster than people aboard and their eyes can take, however short the trip: then the nearest side has to do.</summary>
    [Fact]
    public void It_is_never_whirled_round()
    {
        var random = new Random(6);
        foreach (double seconds in new[] { 6.0, 8, 12, 17.5, 34 })
            for (int i = 0; i < 200; i++)
            {
                Quaternion entered = Any(random), seat = Any(random);
                Righting righting = Righting.Plan(entered, Way, seat, 1, seconds - 1, _ => 10, 100);
                Assert.True(righting.Angle / righting.Seconds <= 20.01, $"{righting.Angle:0} degrees in {righting.Seconds:0.0} s");
                Assert.True(righting.From + righting.Seconds <= seconds - 1 + 1e-6);
            }
    }

    /// <summary>A ship too broad for the opening nose first goes on as it came in, by its nearest side; but one that wouldn't fit either way looks ahead.</summary>
    [Fact]
    public void It_isnt_turned_to_where_it_wouldnt_fit()
    {
        Quaternion entered = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Transform(Vector3.Up, Way), 1.4f) * Way);
        Quaternion ahead = Straighten.NoseFirst(entered, Way, entered);
        double Width(Quaternion q, double nose, double side) => Math.Abs(Quaternion.Dot(q, ahead)) > 0.999 ? nose : side;
        Assert.True(Righting.Plan(entered, Way, Quaternion.Identity, 1, 34, q => Width(q, 120, 60), 100).Angle < 46);
        Assert.Equal(80.2, Righting.Plan(entered, Way, Quaternion.Identity, 1, 34, q => Width(q, 60, 120), 100).Angle, 0);
        Assert.Equal(80.2, Righting.Plan(entered, Way, Quaternion.Identity, 1, 34, q => Width(q, 120, 130), 100).Angle, 0);
    }

    [Fact]
    public void With_nobody_to_fly_it_the_nearest_side_does()
    {
        Quaternion entered = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Up, 1.4f) * Way);
        Assert.True(Righting.Plan(entered, Way, null, 1, 34, _ => 10, 100).Angle < 46);
        Assert.Equal(0, Righting.None(entered).Angle, 2);
    }

    /// <summary>A long ship that comes in broadside needs room for its length on the way round, both across and along.</summary>
    [Fact]
    public void Room_is_kept_for_it_while_it_turns()
    {
        Quaternion entered = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Transform(Vector3.Up, Way), MathF.PI / 2) * Way);
        var hull = new List<(Vector3D At, double Half)>();
        for (double x = -70; x <= 70; x += 5)
            hull.Add((new Vector3D(x, 0, 0), 3)); // across the tunnel, as it came in
        Righting righting = Righting.Plan(entered, Way, Quaternion.Identity, 1, 34, _ => 10, 1000);
        Assert.Equal(90, righting.Angle, 1);
        var swept = righting.Swept(hull, Way).ToList();
        Assert.True(swept.Max(b => Math.Abs(b.At.X)) > 69 && swept.Max(b => Math.Abs(b.At.Z)) > 69);
        Assert.Contains(swept, b => Math.Abs(b.At.X) > 30 && Math.Abs(b.At.Z) > 30);
        Assert.True(swept.Max(b => Math.Abs(b.At.Y)) < 0.5, "it is turned about another axis than its hull");
        Assert.Equal(hull.Count, Righting.None(entered).Swept(hull, Way).Count());
    }
}
