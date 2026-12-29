using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>
/// The glass of a ship that goes through an opening of 50 m, told of it by Rules/GlassCut.cs and cut off there by WormholeGlass.hlsl:
/// it must go by the rule that hides the flames (Rules/GoneIn.cs) and the hull (the shroud), or a window would show without its ship.
/// </summary>
public class GlassCutTests
{
    // WormholeGlass.hlsl's own sum, line for line (OutOfSight, and the eye from the middle of the opening).
    private static bool OutOfSight(Vector3D eyeAt, Vector3D glassAt, GlassCut o)
    {
        Vector3D eye = eyeAt - o.Stands, at = glassAt - o.Stands;
        double from = Vector3D.Dot(eye, o.Way), to = Vector3D.Dot(at, o.Way);
        if (o.Radius <= 0 || (o.Inside && from > 0)) return false;   // (none there: its loop ends at that one)
        bool gone = to > 0;
        bool through = gone != (from > 0) && (eye + (at - eye) * (from / (from - to))).Length() < o.Open;
        if (!gone) return through;
        return !through && to < o.Deep && (at - o.Way * to).Length() < 1.2 * o.Radius;
    }

    private static readonly Vector3D Stands = new(4e6, -2e5, 7e6), Way = Vector3D.Normalize(new Vector3D(1, 2, -3));
    private static readonly Vector3D Across = Vector3D.Normalize(Vector3D.Cross(Way, new Vector3D(0, 1, 0))), Up = Vector3D.Cross(Way, Across);
    private const double Radius = 50;

    private static GlassCut Opening(double stage = 1, bool inside = false, double deep = double.PositiveInfinity) => GlassCut.Of(Stands, Way * 7, Radius, stage, 22, deep, inside);
    /// <summary>A spot so far behind the opening, and so far off its axis, in metres.</summary>
    private static Vector3D Spot(double deep, double off, double up = 0) => Stands + Way * deep + Across * off + Up * up;

    [Fact]
    public void Glass_that_has_gone_in_is_hidden_just_where_a_flame_beside_it_is()
    {
        var random = new Random(5);
        int hidden = 0, seen = 0;
        for (int i = 0; i < 20000; i++)
        {
            Vector3D eye = Spot(1200 * random.NextDouble() - 600, 800 * random.NextDouble() - 400, 800 * random.NextDouble() - 400);
            Vector3D glass = Spot(500 * random.NextDouble() + 0.01, 140 * random.NextDouble() - 70, 140 * random.NextDouble() - 70);
            bool gone = GoneIn.Hidden(eye - Stands, glass - Stands, Way, Radius, double.PositiveInfinity, 1.2, aboard: false);
            Assert.Equal(gone, OutOfSight(eye, glass, Opening()));
            (hidden, seen) = gone ? (hidden + 1, seen) : (hidden, seen + 1);
        }
        Assert.True(hidden > 1000 && seen > 1000, $"{hidden} hidden, {seen} seen");
    }

    [Fact]
    public void A_window_that_slides_in_is_seen_through_the_opening_until_its_edge_stands_before_it()
    {
        Vector3D beside = Spot(-40, 200);   // (50 m from the middle the look at a window 10 m off the axis passes the edge as that is 10.67 m in)
        Assert.False(OutOfSight(beside, Spot(-1, 10), Opening()));
        Assert.False(OutOfSight(beside, Spot(10.6, 10), Opening()));
        Assert.True(OutOfSight(beside, Spot(10.8, 10), Opening()));
    }

    [Fact]
    public void What_is_still_out_is_hidden_only_by_the_back_of_the_opening()
    {
        Vector3D window = Spot(-20, 10);
        Assert.False(OutOfSight(Spot(-200, 30), window, Opening()));   // from in front
        Assert.False(OutOfSight(Spot(60, 300), window, Opening()));    // from behind, past the edge
        Assert.True(OutOfSight(Spot(200, 10), window, Opening()));     // from behind: the opening's back stands before it
    }

    [Fact]
    public void The_crew_see_their_own_glass_all_the_way()
    {
        Vector3D bow = Spot(30, 5);
        Assert.False(OutOfSight(Spot(-5, 0), bow, Opening(inside: true)));    // the bow is in, their eyes aren't: they look at it through the opening
        Assert.False(OutOfSight(Spot(0.01, 0), bow, Opening(inside: true)));  // and now they are in too
        Assert.False(OutOfSight(Spot(40, 5), Spot(-30, 5), Opening(inside: true))); // looking back at the stern, still out
        Assert.True(OutOfSight(Spot(40, 300), bow, Opening()));               // their view out there beside it is one like any other
        Assert.True(OutOfSight(Spot(-40, 300), bow, Opening(inside: true)));  // and so it is from in front
    }

    [Fact]
    public void Nothing_told_nothing_hidden() => Assert.False(OutOfSight(Spot(-40, 200), Spot(30, 5), default));

    [Fact]
    public void A_long_ship_is_cut_as_far_in_as_it_reaches() => Assert.True(OutOfSight(Spot(-40, 300), Spot(12 * Radius, 5), Opening()));

    [Fact]
    public void Windows_further_in_than_those_who_go_through_are_somebody_elses()
    {
        Vector3D beside = Spot(-40, 300);   // (another ship is about behind this opening, about to go through one of its own)
        Assert.True(OutOfSight(beside, Spot(2.1 * Radius, 5), Opening(deep: 2.1)));       // theirs, to the bow, and a frame further on
        Assert.True(OutOfSight(beside, Spot(2.1 * Radius + 3, 5), Opening(deep: 2.1)));
        Assert.False(OutOfSight(beside, Spot(3.1 * Radius + 4, 5), Opening(deep: 2.1)));  // the other's: a step further at the most
    }

    [Fact]
    public void As_the_opening_gives_way_what_is_in_there_goes_and_what_is_out_stays()
    {
        Vector3D front = Spot(-200, 0);
        Assert.False(OutOfSight(front, Spot(30, 5), Opening(stage: 1.1)));    // its edge still stands
        Assert.True(OutOfSight(front, Spot(30, 5), Opening(stage: 1.95)));
        Assert.False(OutOfSight(front, Spot(-30, 5), Opening(stage: 1.95)));
    }

    [Fact]
    public void While_its_edge_moves_its_back_still_stands_before_what_is_out()
    {
        // (Told it was shut, it let the windows of a ship that is still out show through it, from behind.)
        foreach (double stage in new[] { 0.8, 0.9, 1.2, 1.3 })
        {
            double open = Opening(stage).Open;
            Assert.InRange(open, MouthCycle.Inscribed(stage, 22) * Radius - Radius / 16, Math.Min(1, MouthCycle.Inscribed(stage, 22)) * Radius);
            Assert.True(OutOfSight(Spot(200, 0), Spot(-20, 0.5 * open), Opening(stage)));
        }
    }

    [Fact]
    public void It_is_told_the_same_from_one_frame_to_the_next()
    {
        Assert.Equal(Opening(), Opening());
        Assert.Equal(Opening(stage: 1), Opening(stage: 1.05));   // begins to close: nothing of it has moved yet
        Assert.NotEqual(Opening(), Opening(inside: true));
        // Its whole life through, from nothing to nothing, it is told no more often than its edge has steps, there and back.
        for (int seed = 0; seed < 64; seed++)
        {
            Assert.Equal(Radius, GlassCut.Of(Stands, Way, Radius, 1, seed, 1, false).Open);
            var told = Enumerable.Range(0, 2001).Select(i => GlassCut.Of(Stands, Way, Radius, i / 1000.0, seed, 1, false)).ToList();
            Assert.InRange(told.Zip(told.Skip(1)).Count(t => t.First != t.Second), 2, 32);
        }
        // And as a ship goes in where another is about behind the opening, a few times on its way.
        var way = Enumerable.Range(0, 400).Select(i => Opening(deep: i / 100.0)).ToList();
        Assert.InRange(way.Distinct().Count(), 2, 5);
    }

    [Fact]
    public void Of_too_many_the_nearest_are_told_and_a_look_round_changes_nothing()
    {
        GlassCut[] all = new[] { 900, 100, 5000, 300, 40, 700, 6000, 800, 200, 1200 }.Select(far => GlassCut.Of(Stands + Way * far, Way, Radius, 1, 22, 1, false)).ToArray();
        GlassCut[] told = GlassCut.Told(all, Stands);
        Assert.Equal(all.Where((_, i) => i is not (2 or 6)), told);
        Assert.Equal(told, GlassCut.Told(all, Stands + Way * 150));   // others are the nearest now, but the same eight
        Assert.Equal(all[..3], GlassCut.Told(all[..3], Stands));
    }
}
