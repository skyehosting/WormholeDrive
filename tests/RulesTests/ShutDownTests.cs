using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>A tunnel is shut on the ships in it: who drops out, and where.</summary>
public class ShutDownTests
{
    private static readonly Vector3D From = new(120_000, -4_000, 77_000), Way = Vector3D.Normalize(new Vector3D(1, 0.2, -0.4));

    [Fact]
    public void Who_is_nearly_there_or_waits_at_the_end_arrives()
    {
        Assert.True(DropSpots.Drops(riding: true, 20));
        Assert.True(DropSpots.Drops(riding: true, 3));
        Assert.False(DropSpots.Drops(riding: true, 2.9));
        Assert.False(DropSpots.Drops(riding: false, 0));       // waits for its turn at the exit, or steered out already
    }

    [Theory]
    [InlineData(10_000), InlineData(100_000), InlineData(4_000_000)]
    public void Ships_close_behind_each_other_come_out_in_line_and_not_in_each_other(double metres)
    {
        var spots = new DropSpots();
        var out1 = new List<(Vector3D At, double Radius, double Share)>();
        // Twenty that went in one second apart, on a trip of 20 s: on a short one they are only a few metres apart by the share they have.
        for (int i = 0; i < 20; i++)
        {
            double share = 0.9 - i * 0.002, radius = 20 + 17 * (i * 7 % 10);
            out1.Add((spots.Keep(i, From + Way * (metres * share), Way, metres * share, radius), radius, share));
        }
        for (int i = 0; i < 20; i++)
            for (int k = i + 1; k < 20; k++)
                Assert.True((out1[i].At - out1[k].At).Length() >= out1[i].Radius + out1[k].Radius, $"{i} and {k}");
        if (metres > 1e6)
            Assert.All(out1, o => Assert.True((o.At - From - Way * (metres * o.Share)).Length() < 1)); // (far apart anyway: each exactly where it had got to)
        Assert.All(out1, o => Assert.InRange(Vector3D.Dot(o.At - From, Way), -1, metres * o.Share + 1));  // never further than they had come
    }

    [Fact]
    public void Where_the_way_begins_they_come_out_beside_each_other()
    {
        var spots = new DropSpots();
        List<Vector3D> at = Enumerable.Range(0, 20).Select(i => spots.Keep(i, From + Way * 30, Way, 30, 60)).ToList();
        for (int i = 0; i < 20; i++)
            for (int k = i + 1; k < 20; k++)
                Assert.True((at[i] - at[k]).Length() >= 120);
        Assert.All(at, a => Assert.True((a - From).Length() < 2000));
    }

    /// <summary>The look for room moves each somewhere else, by up to 1,200 m: whoever lands in another's place looks again from further back.</summary>
    [Theory]
    [InlineData(1), InlineData(2), InlineData(3), InlineData(4), InlineData(5)]
    public void Wherever_room_is_found_nobody_ends_up_in_another(int seed)
    {
        var chance = new Random(seed);
        var spots = new DropSpots();
        double[] radius = Enumerable.Range(0, 20).Select(_ => 15 + 150 * chance.NextDouble()).ToArray();
        var wanted = new Vector3D[20];
        for (int i = 0; i < 20; i++)
            wanted[i] = spots.Keep(i, From + Way * (9_000 - 28 * i), Way, 9_000 - 28 * i, radius[i]);
        var final = new Vector3D[20];
        foreach (int i in Enumerable.Range(0, 20).OrderBy(_ => chance.Next()))   // (they finish in any order)
            for (int look = 0; ; look++)
            {
                Vector3D found = look < 6 ? wanted[i] + new Vector3D(chance.NextDouble() - 0.5, chance.NextDouble() - 0.5, chance.NextDouble() - 0.5) * 1380 : wanted[i];
                if (spots.Clear(i, found, radius[i]))
                {
                    final[i] = spots.Hold(i, found, radius[i]);
                    break;
                }
                Assert.True(look < 7);
                wanted[i] = spots.Keep(i, found, Way, 9_000, radius[i]);
            }
        for (int i = 0; i < 20; i++)
            for (int k = i + 1; k < 20; k++)
                Assert.True((final[i] - final[k]).Length() >= radius[i] + radius[k], $"{i} and {k}");
    }

    [Fact]
    public void A_place_is_kept_a_moment_after_and_then_free_again()
    {
        var spots = new DropSpots();
        spots.Hold(1, From, 50);
        spots.Tick(1e6);
        Assert.False(spots.Clear(2, From, 50));
        spots.Out(1, until: 105);
        spots.Tick(104);
        Assert.False(spots.Clear(2, From, 50));
        spots.Tick(105);
        Assert.True(spots.Clear(2, From, 50));
        spots.Out(99, 1);   // never had one
    }

    [Fact]
    public void Nobody_comes_out_in_a_planets_pull_or_a_safe_zone()
    {
        (Vector3D, double)[] closed = [(From, 60_000), (From + new Vector3D(59_500, 0, 0), 1_500), (From + new Vector3D(63_000, 0, 0), 1_500)];   // a zone at the edge of the pull, and another behind it
        foreach (Vector3D at in new[] { From, From + new Vector3D(30_000, 0, 0), From + new Vector3D(59_990, 5, 0), From + new Vector3D(0, 61_000, 0), From + new Vector3D(63_000, 0, 0) })
        {
            Vector3D put = DropSpots.Outside(at, 100, closed);
            Assert.All(closed, c => Assert.True((put - c.Item1).Length() >= c.Item2 + 100));
        }
        Vector3D clear = From + new Vector3D(0, 70_000, 0);
        Assert.Equal(clear, DropSpots.Outside(clear, 100, closed));
        Assert.Equal(clear, DropSpots.Outside(clear, 100, []));
    }
}
