using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class TornEdgeTests
{
    private static readonly TornEdge Ring = new(50, 17);

    [Fact]
    public void It_is_whole_as_it_starts_to_close_and_shut_when_it_cuts()
    {
        for (double a = -3.1; a < 3.1; a += 0.1)
        {
            Assert.Equal(50, Ring.Edge(1.0001, a), 1);
            Assert.InRange(Ring.Edge(TornEdge.CutsAt, a), 0, 4);
        }
    }

    [Fact]
    public void The_edge_never_stands_inside_what_the_server_lets_through()
    {
        for (double s = 1; s < 2; s += 0.01)
            for (double a = -3.1; a < 3.1; a += 0.2)
                Assert.True(Ring.Edge(s, a) >= 50 * MouthCycle.Inscribed(s, 17) - 1e-6);
    }

    [Fact]
    public void It_passes_over_every_block_in_its_way_on_the_way_in()
    {
        foreach (double at in new[] { 3.0, 12, 25, 44 })
        {
            int met = 0;
            for (double s = 1; s < TornEdge.CutsAt; s += 0.03)
                if (Ring.Meets(s, s + 0.03, 1.2, at, 1.5))
                    met++;
            Assert.InRange(met, 1, 33);
        }
    }

    [Fact]
    public void It_passes_over_every_block_in_its_way_on_the_way_out()
    {
        foreach (double at in new[] { 5.0, 12, 25, 44 })
        {
            int met = 0;
            for (double s = MouthCycle.WarpUntil; s < 1; s += 0.03)
                if (Ring.Meets(s, s + 0.03, 1.2, at, 1.5))
                    met++;
            Assert.InRange(met, 1, 21);
        }
    }

    [Fact]
    public void While_it_tears_open_it_touches_only_what_it_gets_to()
    {
        Assert.Equal(0, Ring.Edge(MouthCycle.WarpUntil, 0.4), 9);
        for (double s = MouthCycle.WarpUntil; s < 1; s += 0.03)
            for (double a = -3.1; a < 3.1; a += 0.3)
            {
                Assert.False(Ring.Meets(s, s + 0.03, a, 60, 1.5));                     // out past where it will stand
                double edge = Ring.Edge(s + 0.03, a);
                Assert.True(Ring.Meets(s, s + 0.03, a, edge, 1.5));                    // what it stands on
                Assert.False(Ring.Meets(s, s + 0.03, a, edge + 8, 1.5));               // not yet there
            }
    }

    [Fact]
    public void A_ship_that_stays_well_inside_is_never_touched()
    {
        // Through the middle of one that is nearly open, 20 m across in an opening 100 m wide.
        for (double s = 0.9; s < 1; s += 0.01)
            for (double a = -3.1; a < 3.1; a += 0.2)
                if (Ring.Edge(s, a) > 12 && Ring.Edge(s + 0.01, a) > 12)
                    Assert.False(Ring.Meets(s, s + 0.01, a, 9, 1.5));
    }

    [Fact]
    public void It_leaves_alone_what_is_outside_it()
    {
        for (double s = 1; s < 2; s += 0.03)
            Assert.False(Ring.Meets(s, s + 0.03, 1.2, 60, 1.5));
    }

    /// <summary>A ship of ten blocks in a row, two of them in the way of the closing edge.</summary>
    private static readonly double[] Row = [-4, -3, -2, -1, -0.1, 0.1, 1, 2, 3, 4];

    private static List<double> SeamOf(IEnumerable<double> ship, Func<double, bool> spared) =>
        TornEdge.Seam(ship.ToList(), depth => (depth, Math.Abs(depth) - 0.125), spared);

    [Fact]
    public void A_ship_half_way_through_is_cut_where_the_edge_shuts() => Assert.Equal([-0.1, 0.1], SeamOf(Row, _ => false));

    [Fact]
    public void One_that_stands_in_a_safe_zone_there_is_left_whole()
    {
        Assert.Empty(SeamOf(Row, _ => true));
        Assert.Empty(SeamOf(Row, depth => depth > 0));     // half a cut would only leave it hanging
        Assert.Equal(2, SeamOf(Row, depth => depth > 1).Count); // (the zone begins further on: the game lets that part be damaged)
    }

    [Fact]
    public void One_beside_the_opening_or_only_just_touching_it_is_not_cut()
    {
        Assert.Empty(SeamOf(Row.Where(d => d > 0.5), _ => false));
        Assert.Empty(SeamOf(Row.Where(d => d > -0.5), _ => false));
    }

    [Fact]
    public void Sectors_go_all_the_way_round()
    {
        var seen = new HashSet<int>();
        for (double a = -Math.PI; a <= Math.PI; a += 0.01)
            seen.Add(TornEdge.Sector(a));
        Assert.Equal(TornEdge.Sectors, seen.Count);
        Assert.All(seen, s => Assert.InRange(s, 0, TornEdge.Sectors - 1));
    }

    [Fact]
    public void A_cut_leaves_no_two_blocks_touching_across_it()
    {
        // Rows of small blocks along every kind of slanted plane: whatever stays on one side is more than a cell from the other.
        var half = new Vector3D(0.125);
        foreach (Vector3D raw in new[] { new Vector3D(0, 0, 1), new Vector3D(1, 1, 0), new Vector3D(1, 1, 1), new Vector3D(0.2, 0.9, 0.3) })
        {
            Vector3D axis = Vector3D.Normalize(raw);
            var ahead = new HashSet<Vector3I>();
            var behind = new HashSet<Vector3I>();
            for (int x = -6; x <= 6; x++)
                for (int y = -6; y <= 6; y++)
                    for (int z = -6; z <= 6; z++)
                    {
                        double depth = Vector3D.Dot(new Vector3D(x, y, z) * 0.25 + half, axis);
                        if (TornEdge.Gap(depth, axis, half) > TornEdge.Kerf)
                            (depth > 0 ? ahead : behind).Add(new Vector3I(x, y, z));
                    }
            Assert.NotEmpty(ahead);
            Assert.NotEmpty(behind);
            foreach (Vector3I a in ahead)
                foreach (Vector3I step in new[] { new Vector3I(1, 0, 0), new Vector3I(-1, 0, 0), new Vector3I(0, 1, 0), new Vector3I(0, -1, 0), new Vector3I(0, 0, 1), new Vector3I(0, 0, -1) })
                    Assert.DoesNotContain(a + step, behind);
        }
    }
}
