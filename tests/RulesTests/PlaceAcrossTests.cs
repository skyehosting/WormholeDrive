using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Client;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Ships come out of the exit where across the entrance they went in. (In one collection with <see cref="RideTests"/>, for it runs a player's view of a trip as well.)</summary>
[Collection("Ride")]
public class PlaceAcrossTests
{
    private static readonly Vector3D North = new(0, 0, -1);

    [Fact]
    public void Where_it_went_in_there_it_comes_out()
    {
        var place = new Vector3D(-12, 7, 0);
        Assert.Equal(place, PlaceAcross.AtExit(place, 60, 60, 20));
        Assert.Equal(place, PlaceAcross.AtExit(place, 60, 200, 20)); // (never further from the middle than it was)
        Assert.Equal(Vector3D.Zero, PlaceAcross.AtExit(Vector3D.Zero, 60, 60, 20));
        Vector3D nearer = PlaceAcross.AtExit(place, 60, 30, 5);
        Assert.Equal(-6, nearer.X, 6);
        Assert.Equal(3.5, nearer.Y, 6);
    }

    [Theory]
    [InlineData(60, 60, 20)]
    [InlineData(60, 20, 20)]
    [InlineData(20, 120, 30)]
    [InlineData(30, 30, 53.9)]  // as wide as fits
    [InlineData(30, 30, 54)]
    [InlineData(30, 20, 59)]    // wider than its exit: through the middle, as ever
    public void It_never_reaches_the_edge(double entrance, double exit, double width)
    {
        for (double off = 0; off <= entrance; off += entrance / 7)
            for (double a = 0; a < 6; a += 0.7)
            {
                double out1 = PlaceAcross.AtExit(new Vector3D(off * Math.Cos(a), off * Math.Sin(a), 0), entrance, exit, width).Length();
                Assert.True(out1 < 1e-9 || out1 + width / 2 <= 0.9 * exit + 1e-9, $"{out1} m off the middle of {exit}");
                Assert.True(out1 <= off + 1e-9);
            }
    }

    [Fact]
    public void Two_side_by_side_stay_so_and_on_the_same_sides_also_in_a_narrower_exit()
    {
        Vector3D left = PlaceAcross.AtExit(new Vector3D(-30, 0, 0), 60, 45, 15), below = PlaceAcross.AtExit(new Vector3D(0, -30, 0), 60, 45, 15);
        Assert.True(left.X < 0 && left.Y == 0 && below.Y < 0 && below.X == 0);
    }

    [Fact]
    public void Through_an_exit_that_faces_another_way_the_place_turns_as_the_ship_does()
    {
        var place = new Vector3D(10, -4, 0);
        foreach (Vector3D way in new Vector3D[] { new(0, 0, -1), new(1, 0, 0), new(0, 1, 0), new(0.3, -0.8, 0.5), new(0, 0, 1) })
        {
            Vector3D leaves = Vector3D.Normalize(way), out1 = PlaceAcross.InWorld(place, North, leaves);
            Assert.Equal(0, Vector3D.Dot(out1, leaves), 4);
            Assert.Equal(place.Length(), out1.Length(), 4);
            // Its own right and up, as it is turned, still point the same way from it to the middle.
            Quaternion turned = Flying.Turns(North, leaves) ? Flying.Out(North, leaves, Flying.Frame(North)) : Flying.Frame(North);
            Vector3D seen = Vector3D.Transform(out1, Quaternion.Inverse(turned));
            Assert.Equal(place.X, seen.X, 3);
            Assert.Equal(place.Y, seen.Y, 3);
        }
        // (Two ways all but alike, to either side of where a tunnel's own directions change over: the ship isn't turned there, so nor is its place.)
        Vector3D one = Vector3D.Normalize(new Vector3D(Math.Sqrt(1 - 0.8999 * 0.8999), 0.8999, 0)), other = Vector3D.Normalize(new Vector3D(Math.Sqrt(1 - 0.9001 * 0.9001), 0.9001, 0));
        Assert.Equal(0, (PlaceAcross.InWorld(place, one, other) - PlaceAcross.InWorld(place, one, one)).Length(), 3);
    }

    [Fact]
    public void The_tunnel_goes_from_the_one_place_to_the_middle_and_on_to_the_other_and_never_past_them()
    {
        Vector3D wentIn = new(20, 0, 0), place = new(15, 0, 0);
        Assert.Equal(-20, PlaceAcross.TunnelFrom(wentIn, place, 0, 40).X, 6);
        Assert.Equal(0, PlaceAcross.TunnelFrom(wentIn, place, 1, PlaceAcross.Drifts).X, 6);
        Assert.Equal(-15, PlaceAcross.TunnelFrom(wentIn, place, 1, 0).X, 6);
        Assert.Equal(-15, PlaceAcross.TunnelFrom(wentIn, place, 1, -8).X, 6); // (it waits for its turn at the exit)
        for (double settled = 0; settled <= 1; settled += 0.1)
            for (double left = 0; left < 4; left += 0.1)
                Assert.InRange(PlaceAcross.TunnelFrom(wentIn, place, settled, left).X, -20, 0);
    }

    /// <summary>How far across the tunnel's middle is from the ship, frame by frame, until it is let out.</summary>
    private static List<(double Left, Vector3D Off)> Trip(RideNews news)
    {
        MouthView entrance = new(new Vector3D(1e6, 2e5, -3e5), North, 60), exit = new(new Vector3D(1e6, 2e5, -13e5), North, 60);
        var ride = new RideView(new FieldMaterial(), new SoundBoard(), null, 1f);
        ride.Begin(news);
        var all = new List<(double, Vector3D)>();
        for (int i = 0; i <= news.Seconds * 60; i++)
        {
            Vector3D ship = TransitLanes.PositionOf(7) + North * (100 * i / 60.0);
            ride.Tick(100 + i / 60.0, ship, id => id == 1 ? entrance : exit, out _, new Pose(ship, Quaternion.Identity));
            var now = ride.InLaneNow!.Value;
            all.Add((now.Left, now.Line.Aside(ship)));
        }
        return all;
    }

    private static RideNews News(double seconds) => new(9, 7, North, 1, 2, -North * 70 - new Vector3D(20, 5, 0), 70, 60, 60, 100, 100, 1000, seconds, 0);

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(12)]
    public void The_player_sees_the_exit_come_round_their_ship_as_it_will_stand_and_nothing_leaps(double seconds)
    {
        List<(double Left, Vector3D Off)> trip = Trip(News(seconds) with { Place = new Vector3D(18, 4.5, 0) });
        Assert.Equal(20, trip[0].Off.X, 3);
        Assert.Equal(18, trip[^1].Off.X, 1);
        Assert.Equal(4.5, trip[^1].Off.Y, 1);
        Assert.All(trip.Zip(trip.Skip(1)), s => Assert.InRange((s.First.Off - s.Second.Off).Length(), 0, 0.25));
        if (seconds > 6)
            Assert.Contains(trip, s => s.Off.Length() < 0.01);
    }

    [Fact]
    public void From_an_older_server_that_says_nothing_of_it_they_come_out_through_the_middle_as_before() =>
        Assert.Equal(0, Trip(News(12))[^1].Off.Length(), 3);

    [Fact]
    public void A_trip_written_down_by_an_older_version_is_read_and_one_of_now_keeps_its_place()
    {
        var note = new TripNote(12, 40, 300, 100, 5, 2, 30, 3, 50, 60, false, new Vector3D(1, 2, 3), 25, 50, 1200, [], []);
        string old = System.Text.Json.JsonSerializer.Serialize(note);
        Assert.DoesNotContain("Aside", old);
        Assert.Null(System.Text.Json.JsonSerializer.Deserialize<TripNote>(old)!.Aside);
        string now = System.Text.Json.JsonSerializer.Serialize(note with { Aside = new Vector3D(3, -8, 0) });
        Assert.Equal(new Spot(3, -8, 0), System.Text.Json.JsonSerializer.Deserialize<TripNote>(now)!.Aside);
    }
}
