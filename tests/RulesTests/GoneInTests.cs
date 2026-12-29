using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>A flame or a fire on a ship that goes through an opening of 50 m, whose hidden room is 3 radii deep and 1.1 wide.</summary>
public class GoneInTests
{
    private static readonly Vector3D Way = new(0, 0, -1);
    private static readonly Vector3D Flame = new(0, 0, -30);
    private const double Radius = 50, Deep = 3, Wide = 1.1;

    private static bool Hidden(Vector3D eye, Vector3D at, bool aboard = false, double deep = Deep) => GoneIn.Hidden(eye, at, Way, Radius, deep, Wide, aboard);

    [Fact]
    public void Gone_in_and_seen_past_the_edge_it_is_hidden() => Assert.True(Hidden(new Vector3D(300, 0, 60), Flame));

    [Fact]
    public void Looked_at_through_the_opening_it_is_seen() => Assert.False(Hidden(new Vector3D(0, 0, 200), Flame));

    [Fact]
    public void From_behind_the_opening_it_is_hidden_as_the_hull_is() => Assert.True(Hidden(new Vector3D(0, 0, -400), Flame));

    [Fact]
    public void Those_aboard_with_their_eyes_in_the_tunnel_see_it() => Assert.False(Hidden(new Vector3D(0, 0, -20), Flame, aboard: true));

    [Fact]
    public void Those_aboard_who_look_from_outside_past_the_edge_do_not() => Assert.True(Hidden(new Vector3D(300, 0, 60), Flame, aboard: true));

    [Fact]
    public void Still_in_front_of_the_opening_it_is_seen() => Assert.False(Hidden(new Vector3D(300, 0, 60), new Vector3D(0, 0, 10)));

    [Fact]
    public void Outside_the_room_it_is_none_of_the_ship()
    {
        Assert.False(Hidden(new Vector3D(300, 0, 60), new Vector3D(0, 0, -200)));          // deeper than what goes through
        Assert.False(Hidden(new Vector3D(300, 0, 60), new Vector3D(70, 0, -30)));          // beside the opening, not in it
        Assert.False(Hidden(new Vector3D(300, 0, 60), Flame, deep: 0));                    // nobody has gone in yet
    }

    [Fact]
    public void One_that_is_hidden_already_stays_so_until_it_is_clearly_out()
    {
        // Seen from behind the opening it comes out through the plane: a metre's slack there.
        var behind = new Vector3D(300, 0, -100);
        var justOut = new Vector3D(0, 0, 0.5);
        Assert.False(Hidden(behind, justOut));
        Assert.True(GoneIn.Hidden(behind, justOut, Way, Radius, Deep, Wide, aboard: false, slack: 1));
        Assert.False(GoneIn.Hidden(behind, new Vector3D(0, 0, 2), Way, Radius, Deep, Wide, aboard: false, slack: 1));
        // Seen from the side it comes into sight through the opening as the look at it crosses the edge: the same there.
        var side = new Vector3D(300, 0, 60);
        var atTheEdge = new Vector3D(0, 0, -11.85);   // the look at it crosses the plane 49.5 m from the middle
        Assert.False(Hidden(side, atTheEdge));
        Assert.True(GoneIn.Hidden(side, atTheEdge, Way, Radius, Deep, Wide, aboard: false, slack: 1));
        Assert.False(GoneIn.Hidden(side, new Vector3D(0, 0, -11), Way, Radius, Deep, Wide, aboard: false, slack: 1));
    }

    [Fact]
    public void At_an_exit_what_is_still_behind_it_is_hidden_and_what_is_out_is_seen()
    {
        var back = new Vector3D(0, 0, 1);
        Assert.True(GoneIn.Hidden(new Vector3D(300, 0, -60), new Vector3D(0, 0, 30), back, Radius, Deep, Wide, aboard: false));
        Assert.False(GoneIn.Hidden(new Vector3D(300, 0, -60), new Vector3D(0, 0, -5), back, Radius, Deep, Wide, aboard: false));
    }

    /// <summary>A part of the ship (a block, a piece of its armour) is left out of the picture only while no spot of it could be seen; and mostly then, or it would be of no use.</summary>
    [Fact]
    public void A_part_is_hidden_whole_only_if_no_spot_of_it_is_to_be_seen()
    {
        var random = new Random(3);
        double Any(double most) => (2 * random.NextDouble() - 1) * most;
        int whole = 0, could = 0;
        for (int i = 0; i < 4000; i++)
        {
            var eye = new Vector3D(Any(400), Any(400), Any(400));
            var middle = new Vector3D(Any(45), Any(45), -160 * random.NextDouble());
            Vector3D x = new Vector3D(1, 0, 0) * (4 * random.NextDouble()), y = new Vector3D(0, 1, 0) * (4 * random.NextDouble()), z = new Vector3D(0, 0, 1) * (4 * random.NextDouble());
            bool all = true;
            for (int corner = 0; corner < 27; corner++) // (its corners, the middles of its edges and faces, and its own)
                all &= Hidden(eye, middle + x * (corner % 3 - 1) + y * (corner / 3 % 3 - 1) + z * (corner / 9 - 1), deep: 8);
            bool hidden = GoneIn.Wholly(eye, middle, z.Length(), (x + y + z).Length(), Way, Radius, 8, Wide, spare: 0);
            Assert.False(hidden && !all, $"seen from {eye}, {middle} reaching {x + y + z} is not all out of sight");
            (whole, could) = (whole + (hidden ? 1 : 0), could + (all ? 1 : 0));
        }
        Assert.True(could > 1000 && whole > 0.85 * could, $"{whole} hidden whole of the {could} that could be");
    }

    [Fact]
    public void A_part_of_a_long_ship_is_hidden_however_far_in_it_is() =>
        Assert.True(GoneIn.Wholly(new Vector3D(300, 0, 60), new Vector3D(0, 0, -12 * Radius), 2, 3, Way, Radius, double.PositiveInfinity, Wide, spare: 1));

    [Fact]
    public void A_part_that_is_hidden_whole_already_stays_so_a_little_longer_than_it_took_to_go()
    {
        var behind = new Vector3D(300, 0, -100);
        bool Whole(double deep, double spare) => GoneIn.Wholly(behind, new Vector3D(0, 0, -deep), 2, 3, Way, Radius, 8, Wide, spare);
        Assert.False(Whole(deep: 2.5, spare: 1));
        Assert.True(Whole(deep: 2.5, spare: 0.3));
        Assert.True(Whole(deep: 3.1, spare: 1));
        Assert.False(Whole(deep: 2.2, spare: 0.3));
    }
}
