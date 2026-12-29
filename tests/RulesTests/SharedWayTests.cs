using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Client;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>All ships in a tunnel fly one way, each at its own place along it (0.13.6).</summary>
public class SharedWayTests
{
    private const double Radius = 60, Trip = 40, Dt = 1 / 60.0;

    private static TunnelFlight Fly(SharedWay way, double now, double home, double width = 5, double seconds = Trip) =>
        new(new Flight(seconds, Radius, 30, 30, 60, 60), Radius, Radius, way.Route, width, 2 * width, way.Begins(now, home));

    [Theory]
    [InlineData(1, 89), InlineData(2, 180), InlineData(3, 400), InlineData(9, 1000)]
    public void Who_follows_makes_the_turns_of_those_ahead_a_moment_later_by_the_distance_between_them(int seed, double metres)
    {
        SharedWay way = SharedWay.Dug(new Random(seed), 100, Radius, Trip);
        // It went in three seconds after the first, and flies so far behind.
        TunnelFlight first = Fly(way, 100, 0), second = Fly(way, 103, -metres);
        double later = metres / Radius / TunnelRoute.Speed;
        int seen = 0;
        for (double t = 0; t < Trip; t += 0.1)
        {
            double its = t - 3 + later; // seconds into the second's own trip
            if (its < 0 || its > Trip || first.Bend(t) < 1 || second.Bend(its) < 1)
                continue;
            seen++;
            var (across, up, turn) = first.At(t);
            var (across2, up2, turn2) = second.At(its);
            Assert.True(Flying.Turn(turn, turn2).Length() < 0.002, $"turned otherwise at {t:0.0}");
            Assert.True(Math.Abs(across - across2) + Math.Abs(up - up2) < 0.05, $"another way round something at {t:0.0}");
        }
        Assert.True(seen > 80, $"{seen}");
    }

    /// <summary>A crew that flies upside down feels the same bend the other way round, and nobody has to be rolled for it.</summary>
    [Fact]
    public void Who_flies_upside_down_feels_the_nose_go_the_other_way()
    {
        Quaternion way = Flying.Frame(new Vector3D(0, 0, -1)), over = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Forward, MathF.PI) * way);
        TunnelFlight flight = Fly(new SharedWay(700, 4, 0, Radius), 0, 0);
        var course = new Course(0, 0, Trip, Radius, 20, 1);
        double most = 0;
        for (double t = 10; t < 30; t += 0.25)
        {
            Quaternion a = Flying.At(course, t, 0, way, new Pose(default, way), flight.At(t)).Turn, b = Flying.At(course, t, 0, way, new Pose(default, over), flight.At(t)).Turn;
            Vector3 nose = Vector3.Transform(Vector3.Forward, a), theirs = Vector3.Transform(Vector3.Forward, b);
            Assert.True((nose - theirs).Length() < 1e-4, "the two noses point the same way in the tunnel");
            // How far each crew sees its nose go up, by what was up for them as they went in.
            double up = Vector3.Dot(nose, Vector3.Transform(Vector3.Up, way)), theirUp = Vector3.Dot(theirs, Vector3.Transform(Vector3.Up, over));
            Assert.Equal(up, -theirUp, 4);
            most = Math.Max(most, Math.Abs(up));
        }
        Assert.True(most > 0.05, $"it hardly pitched: {most}");
    }

    [Fact]
    public void It_begins_somewhere_else_each_time_and_leaves_room_for_the_trip_and_those_who_follow()
    {
        var chance = new Random(5);
        List<SharedWay> ways = Enumerable.Range(0, 400).Select(_ => SharedWay.Dug(chance, 10, Radius, Trip)).ToList();
        Assert.True(ways.Min(w => w.Start) < 150 && ways.Max(w => w.Start) > 1_900);
        Assert.Equal(16, ways.Select(w => w.Route).Distinct().Count());
        foreach (SharedWay w in ways)
        {
            Assert.False(w.RunsOut(10 + 300, Trip));
            Assert.True(w.RunsOut(10 + 1_400, Trip));
        }
        // A trip too long for any way: whoever goes in with it still flies along, straight on once the sums run out.
        SharedWay far = SharedWay.Dug(chance, 0, Radius, 3_000);
        Assert.False(far.RunsOut(20, 3_000));
        foreach (double seconds in new[] { 6, 300, 700, 1_000 })
            Assert.True(SharedWay.Dug(chance, 0, Radius, seconds) is var w && w.Begins(0, 0) + 6 * seconds < TunnelRoute.LongestPath && !w.RunsOut(60, seconds), $"{seconds} s");
    }

    [Fact]
    public void After_a_saved_world_is_loaded_it_goes_on_and_a_newcomer_joins_it()
    {
        SharedWay way = SharedWay.Dug(new Random(8), 100, Radius, Trip);
        double begins = way.Begins(107, -230);
        // Loaded again: other clocks, but the same places. Saved 12 s after the first went in.
        SharedWay again = SharedWay.Again(begins, way.Route, since: 1_000 - 12, started: 1_000 - 5, home: -230, Radius);
        Assert.Equal(way.Begins(120, -400), again.Begins(1_008, -400), 6);
        Assert.Equal(way.Route, again.Route);
    }

    /// <summary>The shader takes it apart as this does (WormholePixel.hlsl).</summary>
    [Fact]
    public void The_shader_is_told_exactly_where_a_trip_begins()
    {
        foreach (float flow in new[] { 1f, 3f })
            foreach (double begins in new[] { 0, 0.03125, 50, 1234.56, TunnelRoute.LongestPath, 1e9, double.NaN })
            {
                float way = TunnelRoute.PackBegins(flow, begins), steps = way > 3.5f ? MathF.Floor(way * 0.25f) : 0;
                Assert.Equal(flow, way - 4 * steps);
                Assert.Equal(double.IsNaN(begins) ? 0 : Math.Min(begins, TunnelRoute.LongestPath), steps / 32.0, new Within(1 / 60.0));
            }
        Assert.Equal(1f, TunnelRoute.PackBegins(1f, 0)); // (a trip from an older server is drawn just as before)
    }

    [Fact]
    public void Nothing_stands_close_to_the_way_in_or_out_wherever_a_trip_begins()
    {
        var chance = new Random(2);
        for (int i = 0; i < 2_000; i++)
        {
            double begins = i == 0 ? 0 : 3_000 * chance.NextDouble(), seconds = 11 + 100 * chance.NextDouble(), ends = begins + seconds * TunnelRoute.Speed;
            int first = TunnelRoute.First(begins), end = TunnelRoute.End(begins, TunnelRoute.Stretches(seconds, begins));
            for (int s = first; s < end; s++)
                Assert.InRange((s + 0.5) * TunnelRoute.Stretch, begins + 19.9, ends - 19.9);
            if (seconds > 30)
                Assert.True(end - first >= 4, $"{end - first} stretches in {seconds:0} s from {begins:0}");
        }
        Assert.Equal((1, 7), (TunnelRoute.First(0), TunnelRoute.End(0, TunnelRoute.Stretches(Trip))));
    }

    private sealed class Within(double by) : IEqualityComparer<double>
    {
        public bool Equals(double a, double b) => Math.Abs(a - b) <= by;
        public int GetHashCode(double value) => 0;
    }

    /// <summary>On a jetpack from one ship to another inside the tunnel: the walls, the bridges and the bends stay where they are as the trip changes over.</summary>
    [Theory]
    [InlineData(true, 16, 9, -140), InlineData(false, 16, 9, -140), InlineData(true, 14, 16, 300), InlineData(false, 14, 16, 300)]
    public void Crossing_over_flies_on_along_the_same_walls(bool flies, double at, double age, double metres)
    {
        var axis = new Vector3D(0, 0, -1);
        var ride = new RideView(new FieldMaterial(), new SoundBoard(), null, 1f);
        TunnelView tunnel = TunnelView.Last!;
        Vector3D home = TransitLanes.PositionOf(12);
        var way = new SharedWay(640, 6, 0, Radius);
        RideNews first = new(5, 12, axis, 1, 2, new Spot(0, 0, 50), 57, Radius, Radius, 100, 100, 2000, Trip, 0) { Flies = flies, Begins = way.Begins(0, 0), Route = way.Route };
        RideNews second = first with { Id = 6, Age = age, Changed = true, Begins = way.Begins(at - age, metres) };
        ride.Board(new BoardingNews(1, 40, true));
        double lastWall = double.NaN, lastAlong = 0;
        Vector3D? lastMiddle = null;
        for (double t = 0; t < at + 8; t += Dt)
        {
            if (t == 0)
                ride.Begin(first);
            bool over = t >= at;
            if (over && t - Dt < at)
                ride.Begin(second);
            // They fly the last of the way over in four seconds, and are there as they are told.
            double flown = Math.Clamp((t - at + 4) / 4, 0, 1) * metres * 0.9;
            Vector3D line = home + axis * 100 * t, ship = line + (over ? axis * metres : default), eye = line + axis * flown + new Vector3D(3, 2, 0);
            Assert.True(ride.Tick(50 + t, eye, _ => null, out _, new Pose(ship, Quaternion.Identity), eye));
            uint bits = BitConverter.SingleToUInt32Bits(tunnel.Size);
            Assert.Equal((bits & 0x2000) != 0, flies);
            Assert.Equal((uint)way.Route, bits >> 8 & 15);
            Assert.Equal(over ? second.Begins : first.Begins, tunnel.Begins);
            double size = tunnel.Size, path = (tunnel.State & 0x3FFFF) / TunnelRoute.PathSteps;
            bool onEnd = tunnel.Anchor is TunnelAnchor.Entrance or TunnelAnchor.Exit;
            double origin = Vector3D.Dot(tunnel.At - line, axis) - (onEnd ? tunnel.Held * size : 0), z = (flown - origin) / size;
            double wall = path + z, moved = (flown - lastAlong) / size;
            if (t > 1 && !double.IsNaN(lastWall))
                Assert.True(Math.Abs(wall - lastWall - 6 * Dt - moved) < 0.06, $"the walls jumped {wall - lastWall - 6 * Dt - moved:0.00} radii at {t:0.00}");
            (lastWall, lastAlong) = (wall, flown);
            // By the shared way itself, but for the seconds in which it eases over.
            if (t > 1)
                Assert.Equal(way.Begins(0, 0) + 6 * t + flown / Radius, wall, new Within(0.06));
            if (!flies)
                continue;
            Vec2 bent = TunnelFlight.Axis(z, path / 6, TunnelFlight.ShaderBend(tunnel.Held));
            Vector3D middle = tunnel.At - line - axis * Vector3D.Dot(tunnel.At - line, axis) + new Vector3D(bent.X, bent.Y, 0) * size;
            if (t > 1 && lastMiddle is { } was)
                Assert.True((middle - was).Length() < 0.7, $"the tunnel jumped {(middle - was).Length():0.0} m aside at {t:0.00}");
            lastMiddle = middle;
            // And the others are told the same middle (ShipsFlyOn).
            Assert.True((ride.Bends!.Value.At(flown - (over ? metres : 0)) - middle).Length() < 0.5, $"{ride.Bends.Value.At(flown - (over ? metres : 0))} is not {middle}");
        }
        ride.Dispose();
    }

    [Fact]
    public void At_the_players_own_ship_the_tunnel_is_in_the_middle_and_further_on_it_bends_away()
    {
        var bends = new BentWay(new Way(new Vector3D(5, 6, 7), new Vector3D(0, 0, -1)), -80, Radius, 900, 1);
        Assert.True(bends.At(0).Length() < 1e-9);
        Assert.InRange(bends.At(400).Length(), 5, 200);
        Vec2 a = TunnelFlight.Axis(480 / Radius, 150, 1), b = TunnelFlight.Axis(80 / Radius, 150, 1);
        Assert.True((bends.At(400) - new Vector3D(a.X - b.X, a.Y - b.Y, 0) * Radius).Length() < 1e-3);
        Assert.Equal(new Vector3D(1, 2, 0), (bends with { Left = new Vector3D(1, 2, 0) }).At(0));
        Assert.Equal((0.0, 0.0, 1.0), (BentWay.Share(-30), BentWay.Share(BentWay.Near), BentWay.Share(BentWay.Far)));
    }
}
