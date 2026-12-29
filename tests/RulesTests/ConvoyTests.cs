using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class ConvoyTests
{
    /// <summary>A hull of 2.5 m blocks filling a box, its middle at 0.</summary>
    private static List<(Vector3D At, double Half)> Hull(double x, double y, double z, double ox = 0, double oy = 0, double oz = 0)
    {
        var all = new List<(Vector3D, double)>();
        for (double a = -x / 2 + 1.25; a <= x / 2 - 1.2; a += 2.5)
            for (double b = -y / 2 + 1.25; b <= y / 2 - 1.2; b += 2.5)
                for (double c = -z / 2 + 1.25; c <= z / 2 - 1.2; c += 2.5)
                    all.Add((new Vector3D(a + ox, b + oy, c + oz), 2.17));
        return all;
    }

    private static List<(Vector3D At, double Half)> Cross() => [.. Hull(10, 10, 80), .. Hull(70, 5, 10, oz: -15), .. Hull(5, 25, 10, oy: 12, oz: -30)];

    [Fact]
    public void A_bubble_holds_every_block_and_hugs_the_ship()
    {
        List<(Vector3D At, double Half)> ship = Cross();
        Bubble bubble = Bubble.Round(ship);
        Assert.All(ship, b => Assert.True(bubble.Reach(b.At) >= b.At.Length() + 1, $"a block sticks out at {b.At}"));
        // Much tighter than a ball round it: straight down it is close to the hull.
        Assert.InRange(bubble.Farthest, 41, 60);
        Assert.True(bubble.Reach(new Vector3D(0.6, -1, 0.3)) < 0.6 * bubble.Farthest);
    }

    [Fact]
    public void Its_skin_is_smooth()
    {
        Bubble bubble = Bubble.Round(Cross());
        double last = bubble.Reach(new Vector3D(1, 0, 0));
        for (double a = 0; a < 2 * Math.PI; a += 0.02)
        {
            double r = bubble.Reach(new Vector3D(Math.Cos(a), 0.2 * Math.Sin(3 * a), Math.Sin(a)));
            Assert.True(Math.Abs(r - last) < 4, $"a step of {Math.Abs(r - last):0.0} m");
            last = r;
        }
    }

    [Fact]
    public void Ships_keep_clear_but_not_farther_than_they_must()
    {
        Bubble big = Bubble.Round(Cross()), small = Bubble.Round(Hull(10, 5, 15));
        double gap = big.GapTo(small);
        Assert.False(big.Touches(small, new Vector3D(0, 0, -gap)));
        Assert.True(big.Touches(small, new Vector3D(0, 0, -0.8 * gap)));
        Assert.InRange(gap, 40 + 7.5, 85);
    }

    /// <summary>Six ships of all shapes go in one after another; nobody ever touches anyone, and each comes up from behind.</summary>
    [Theory]
    [InlineData(6), InlineData(20), InlineData(80)]
    public void A_whole_convoy_never_touches(double seconds)
    {
        const double radius = 84;
        Bubble[] hulls = [Bubble.Round(Cross()), Bubble.Round(Hull(10, 5, 15)), Bubble.Round(Hull(60, 30, 100)), Bubble.Round(Hull(80, 5, 20)), Bubble.Round(Hull(5, 5, 5)), Bubble.Round(Cross())];
        double[] half = [40, 7.5, 50, 10, 2.5, 40], starts = [0, 1.5, 3, 3.5, 5, 9];
        var inside = new List<(int Ship, double Start, Course Course, Bubble Bubble)>();
        int next = 0, together = 0;
        for (double now = 0; now < 9 + seconds; now += 0.05)
        {
            inside.RemoveAll(s => now - s.Start >= seconds);
            while (next < hulls.Length && now >= starts[next])
            {
                Course course = Course.Join(inside.Select(s => (s.Course, s.Bubble)).ToList(), hulls[next], seconds, radius, half[next], next * 17, (next % 3) * 60 - 60, (next % 4) * 40 - 50);
                inside.Add((next, now, course, hulls[next]));
                if (inside.Count > 1)
                    Assert.True(inside[^2].Course.Home - course.Along(0, false) > (seconds > 15 ? 1 : 0.6) * Course.Mist(radius), "a newcomer starts in the mist");
                next++;
            }
            together = Math.Max(together, inside.Count);
            Vector3D At(int i)
            {
                var s = inside[i];
                double t = now - s.Start;
                (double x, double y) = s.Course.Sway(t);
                return new Vector3D(x, y, s.Course.Along(t, free: i == 0)); // the first in is the first out
            }
            for (int i = 0; i < inside.Count; i++)
                for (int j = i + 1; j < inside.Count; j++)
                    Assert.False(inside[i].Bubble.Touches(inside[j].Bubble, At(j) - At(i)), $"ships {inside[i].Ship} and {inside[j].Ship} touch at {now:0.00} s");
        }
        Assert.True(together >= 4);
    }

    /// <summary>The same with ships that fly the tunnel themselves (TunnelFlight): each by a route of its own, swinging tens of metres aside and
    /// turning as they do, going as fast as the tunnel does, which leaves them the least room. Block against block, not by their bubbles.</summary>
    [Theory]
    [InlineData(1.6), InlineData(2.5)]
    public void Ships_that_fly_the_tunnel_never_meet(double wide)
    {
        const double seconds = 60;
        List<(Vector3D At, double Half)>[] ships = [Cross(), Hull(10, 5, 15), Hull(30, 20, 90), Hull(80, 5, 20)];
        double Long(List<(Vector3D At, double Half)> h) => h.Max(b => Math.Abs(b.At.Z)) + 1.25;
        double Broad(List<(Vector3D At, double Half)> h) => h.Max(b => Math.Sqrt(b.At.X * b.At.X + b.At.Y * b.At.Y)) + 1.77;
        Vector3D[] Where(List<(Vector3D At, double Half)> h, Course c, TunnelFlight f, double t)
        {
            Pose p = Flying.At(c, t, c.Along(t, false), Quaternion.Identity, new Pose(default, Quaternion.Identity), f.At(t));
            return h.Select(b => p.At + Vector3D.Transform(new Vector3D(b.At.X, b.At.Y, -b.At.Z), p.Turn)).ToArray();
        }
        foreach (var first in ships)
            foreach (var second in ships)
                for (int id = 1; id <= 16; id += 3)
                {
                    double radius = Math.Max(50, Math.Max(Broad(first), Broad(second)) * wide);
                    Bubble a = Bubble.Round(first), b = Bubble.Round(second);
                    Course ca = Course.Join([], a, seconds, radius, Long(first), id), cb = Course.Join([(ca, a)], b, seconds, radius, Long(second), id + 1);
                    TunnelFlight Plan(List<(Vector3D At, double Half)> h, int route) => new(new Flight(seconds, radius, Long(h) + Doorway.Deep(radius), Long(h) + Doorway.Deep(radius), 100, 100), radius, radius, route & 15, Broad(h), Long(h));
                    TunnelFlight fa = Plan(first, id), fb = Plan(second, id + 1);
                    for (double t = 4; t < seconds; t += 0.8)
                    {
                        Vector3D[] one = Where(first, ca, fa, t), two = Where(second, cb, fb, t - 2);
                        double stern = one.Max(v => v.Z), bow = two.Min(v => v.Z);
                        if (bow - stern > 5)
                            continue; // wholly behind it
                        Assert.True(one.All(v => two.All(w => (v - w).LengthSquared() > 25)), $"two ships meet {t:0.0} s in, on routes {id} and {id + 1}");
                    }
                }
    }

    [Fact]
    public void It_moves_smoothly_and_goes_in_and_out_straight()
    {
        var c = new Course(-120, 500, 20, 84, 40, 5);
        double last = c.Along(0, true), speed = double.NaN;
        for (double t = 1 / 60.0; t <= 20; t += 1 / 60.0)
        {
            double z = c.Along(t, true), v = (z - last) * 60;
            Assert.True(z >= last - 1e-9, "it never backs up");
            if (!double.IsNaN(speed))
                Assert.True(Math.Abs(v - speed) < 4, $"its speed jumped from {speed:0} to {v:0} m/s at {t:0.00} s");
            (last, speed) = (z, v);
        }
        Assert.InRange(c.Along(20, true) - c.Home, 200, 1.5 * Course.Mist(84)); // gone into the mist
        Assert.Equal(c.Home, c.Along(20, false), 6);
        foreach (double t in new[] { 0.0, 19.9, 20 })
        {
            Assert.Equal((0, 0), c.Sway(t));
            Assert.Equal((0, 0, 0), c.Lean(t));
        }
        Assert.Contains(Enumerable.Range(20, 150), i => Math.Abs(c.Lean(i / 10.0).Roll) > 0.05); // and in between it flies
    }

    /// <summary>Whoever stands aboard is flung by any sudden change of speed: there is none as it is taken in, nor as it is let out.</summary>
    [Theory]
    [InlineData(6, -50, -24, false), InlineData(20, -40, -24, true), InlineData(20, 60, 60, false), InlineData(80, 48, 35, false)]
    public void It_goes_in_and_comes_out_at_the_speed_it_had(double seconds, double speedIn, double speedOut, bool free)
    {
        var first = Course.Join([], Bubble.Round(Hull(10, 5, 15)), seconds, 105, 40, 3, speedIn, speedOut);
        var second = Course.Join([(first, Bubble.Round(Hull(10, 5, 15)))], Bubble.Round(Hull(10, 5, 15)), seconds, 105, 40, 3, speedIn, speedOut);
        const double dt = 1 / 600.0;
        foreach (Course c in new[] { first, second })
        {
            Assert.Equal(speedIn, (c.Along(dt, free) - c.Along(0, free)) / dt, 0.6);
            Assert.Equal(speedOut, (c.Along(seconds, free) - c.Along(seconds - dt, free)) / dt, 0.6);
            Assert.Equal(c.Home, c.Along(Math.Max(9, seconds / 2), false), seconds > 12 ? 0.01 : 400);
            for (double t = 0, last = speedIn; t < seconds - 1 / 60.0; t += 1 / 60.0)
            {
                double v = (c.Along(t + 1 / 60.0, free) - c.Along(t, free)) * 60;
                Assert.InRange(Math.Abs(v - last), 0, 6);
                last = v;
            }
        }
    }

    [Fact]
    public void A_step_aboard_is_not_a_throw()
    {
        const double tick = 1 / 60.0;
        var here = new Vector3D(1, 2, 3);
        Assert.False(Footing.Thrown(here, here + new Vector3D(9 * tick, 0, 0), tick, 5));      // running
        Assert.True(Footing.Thrown(here, here + new Vector3D(0, 0, 24 * tick), tick, 1.5));    // the tunnel's speed, kept after a move
        Assert.False(Footing.Thrown(here, here + new Vector3D(0, 0, 30 * tick), tick, 5));     // later on: a jetpack
        Assert.True(Footing.Thrown(here, here + new Vector3D(0, 0, 6 * tick), tick, 0.1));     // just moved: nobody runs yet
        Assert.False(Footing.Thrown(here, here, 0, 0));
        // a ship leaving at 50 m/s, read a tick apart from the person on it: one tick of its flight is not a throw
        Assert.True(Footing.Thrown(here, here + new Vector3D(0, 0, 50 * tick), tick, 0.1));
        Assert.False(Footing.Thrown(here, here + new Vector3D(0, 0, 50 * tick), tick, 0.1, shipSpeed: 50));
        Assert.True(Footing.Thrown(here, here + new Vector3D(0, 0, 3), tick, 0.1, shipSpeed: 50)); // metres out still is
        Assert.True(Footing.Flung(new Vector3(0, 0, 100), 5));
        Assert.False(Footing.Flung(new Vector3(0, 6, 0), 5));
    }

    /// <summary>The test escorts: one waits beside and goes in through the middle without clipping the rim; one closes up from behind and stays.</summary>
    [Theory]
    [InlineData(70, 35), InlineData(-40, 120), InlineData(0, 30), InlineData(160, 25)]
    public void An_escort_lines_up_before_it_goes_in(double aside, double before)
    {
        var axis = Vector3D.Normalize(new Vector3D(2, -1, 0.5));
        Vector3D side = Vector3D.Normalize(Vector3D.Cross(axis, Vector3D.Up)), at = side * aside - axis * before, v = default;
        double t = 0;
        while (Vector3D.Dot(at, axis) + 15 < 0 && t < 30)
        {
            v = Formation.Towards(v, Formation.Thread(at, axis, 15, 55), 1 / 60.0);
            at += v / 60;
            t += 1 / 60.0;
        }
        Assert.True(t < 14, $"it took {t:0.0} s");
        Assert.True((at - axis * Vector3D.Dot(at, axis)).Length() < 15, "well inside the rim");
        Assert.True(Vector3D.Dot(v, axis) > 2, "and on its way in");
    }

    [Fact]
    public void An_escort_keeps_its_place_by_a_moving_ship()
    {
        Vector3D ship = default, along = new(0, 0, -60), at = new(30, 5, 200), v = default, spot = new(0, 0, 90);
        for (int i = 0; i < 60 * 25; i++)
        {
            ship += along / 60;
            v = Formation.Towards(v, Formation.Keep(ship + spot - at, along), 1 / 60.0);
            at += v / 60;
            Assert.True(Vector3D.Dot(at - ship, new Vector3D(0, 0, 1)) > 60, "never into the ship ahead");
        }
        Assert.True((at - ship - spot).Length() < 1);
    }

    /// <summary>The operator's 0.5.0 test: a ship that had to turn was flung off 2.5 km. Its origin is far from its middle here, and it starts turned right round.</summary>
    [Fact]
    public void An_escort_that_turns_is_not_flung_off()
    {
        Vector3D origin = new(25, -10, 30), spot = new(80, 0, -20); // its origin as built; its place
        Quaternion turn = Quaternion.CreateFromAxisAngle(Vector3.Up, 3.0f);
        Vector3D middle = new(140, 0, 10), speed = default, farthest = default;
        for (int i = 0; i < 60 * 20; i++)
        {
            Vector3 turning = Flying.Turn(turn, Quaternion.Identity) * 1.5f;
            turning = turning.Length() > 1.2f ? turning * (1.2f / turning.Length()) : turning;
            speed = Formation.Towards(speed, Formation.Keep(spot - middle, default), 1 / 60.0);
            // What the physics makes of the origin's speed and the turn.
            Vector3D at = middle + Vector3D.Transform(origin, turn);
            at += Formation.AtOrigin(speed, turning, at - middle) / 60;
            if (turning.Length() > 1e-6f)
                turn = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Normalize(turning), turning.Length() / 60) * turn);
            middle = at - Vector3D.Transform(origin, turn);
            if ((middle - spot).Length() > farthest.Length())
                farthest = middle - spot;
        }
        Assert.True(farthest.Length() < 80, $"it got {farthest.Length():0} m away");
        Assert.True((middle - spot).Length() < 1 && Flying.Turn(turn, Quaternion.Identity).Length() < 0.01);
    }

    /// <summary>On a jetpack in the tunnel: nobody leaves it, by the side or the ends, and whoever does nothing comes to rest in it.</summary>
    [Theory]
    [InlineData(60, 0, 0), InlineData(0, 0, 60), InlineData(-40, 30, -60), InlineData(5, 0, 2)]
    public void Free_flight_stays_in_the_tunnel(double x, double y, double z)
    {
        var axis = new Vector3D(0, 0, -1);
        foreach (bool braking in new[] { false, true })
        {
            Vector3D at = new(10, 0, 0), push = new Vector3D(x, y, z) / 4, v = new(x, y, z);
            for (int i = 0; i < 60 * 40; i++)
            {
                if (!braking)
                    v += push / 60; // holding the throttle all the while
                double along = Vector3D.Dot(at, axis), beyond = along > 150 ? along - 150 : along < 0 ? along : 0; // ships from 0 to 150
                v = Drift.Speed(v, at - axis * along, 105, axis, beyond, braking, 1 / 60.0);
                at += v / 60;
                Assert.True(new Vector3D(at.X, at.Y, 0).Length() < 105, "through the wall");
                Assert.InRange(Vector3D.Dot(at, axis), -600, 750);
                Assert.True(v.Length() <= 70.01);
            }
            if (braking)
                Assert.True(v.Length() < 0.5, "it came to rest");
        }
    }

    /// <summary>Afloat away from a ship that is all but out: they stay for the next one. But not in a tunnel that is shut, where every ship comes out at a place of its own.</summary>
    [Theory]
    [InlineData(2, 0, 60, false, true), InlineData(6, 8, 60, false, true), InlineData(20, 8, 60, false, false), InlineData(2, 0, 10, false, false)]
    [InlineData(2, 0, 60, true, false), InlineData(6, 8, 60, true, false)]
    public void Whoever_floats_far_from_a_leaving_ship_waits_for_the_next_but_not_in_a_shut_tunnel(double remaining, double running, double far, bool shut, bool left) =>
        Assert.Equal(left, Drift.LeftBehind(remaining, running, far, shut));

    [Fact]
    public void No_opening_stands_in_another()
    {
        (Vector3D, double)[] standing = [(default, 105), (new Vector3D(0, 0, -2000), 30)];
        Assert.False(Apart.Clear(new Vector3D(200, 0, 0), 105, standing));
        Assert.True(Apart.Clear(new Vector3D(300, 0, 0), 105, standing));
        Vector3D moved = Apart.Further(new Vector3D(0, 0, 40), new Vector3D(0, 0, -1), 105, standing, 20_000)!.Value;
        Assert.True(Apart.Clear(moved, 105, standing) && moved.X == 0 && moved.Z < -261);
        Assert.Null(Apart.Further(default, new Vector3D(0, 0, -1), 105, standing, 100));
    }

    /// <summary>The operator's Pelicans flew sideways: the first seat found was a passenger's.</summary>
    [Fact]
    public void A_ship_faces_where_it_flies_and_not_where_a_passenger_looks()
    {
        Vector3D ahead = new(0, 0, -1), side = new(1, 0, 0), up = new(0, 1, 0);
        (Vector3D, double)[] thrust = [(ahead, 500), (-ahead, 200), (side, 100), (-side, 100), (up, 900), (-up, 100)];
        Assert.Equal(2, SeatRule.Front([(side, false), (-side, false), (ahead, false)], thrust, ahead));
        Assert.Equal(1, SeatRule.Front([(side, true), (ahead, true), (ahead, false)], thrust, ahead));  // a passenger and the pilot
        Assert.Equal(0, SeatRule.Front([(-ahead, true), (ahead, false)], thrust, ahead));              // the pilot looks back: so be it
        Assert.Equal(1, SeatRule.Front([(side, false), (ahead, false)], [], ahead));                   // no thrusters: its long side
    }

    /// <summary>Flown by speeds alone, sixty times a second, as the server does it: the ship must stay on its course and never tumble.</summary>
    [Theory]
    [InlineData(0.3, 0.2, -1), InlineData(0, 1, 0.05), InlineData(-1, 0, 0)]
    public void Flown_by_its_speeds_it_stays_on_course(double x, double y, double z)
    {
        Quaternion way = Flying.Frame(Vector3D.Normalize(new Vector3D(x, y, z)));
        var course = new Course(-140, 500, 20, 84, 40, 11);
        var ship = new Pose(new Vector3D(3, -2, 12), Quaternion.Normalize(way * Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, 2, 3)), 1.1f))); // in sideways
        const double dt = 1 / 60.0;
        Pose at = Flying.At(course, 0, course.Along(0, true), way, ship);
        double spun = 0;
        for (double t = 0; t < 20 - dt; t += dt)
        {
            Pose now = Flying.At(course, t, course.Along(t, true), way, ship), next = Flying.At(course, t + dt, course.Along(t + dt, true), way, ship);
            Assert.True((at.At - now.At).Length() < 0.6, $"{(at.At - now.At).Length():0.0} m off course at {t:0.0} s");
            Assert.True(Flying.Turn(at.Turn, now.Turn).Length() < 0.02, $"turned wrong by {Flying.Turn(at.Turn, now.Turn).Length():0.00} at {t:0.0} s");
            Vector3D velocity = (next.At - now.At) / dt + (now.At - at.At) * 3;
            Vector3 turning = Flying.Turn(now.Turn, next.Turn) * (float)(1 / dt) + Flying.Turn(at.Turn, now.Turn) * 4f;
            spun = Math.Max(spun, turning.Length());
            // What the physics makes of it.
            float angle = turning.Length() * (float)dt;
            Quaternion by = angle > 1e-7f ? Quaternion.CreateFromAxisAngle(Vector3.Normalize(turning), angle) : Quaternion.Identity;
            at = new Pose(at.At + velocity * dt, Quaternion.Normalize(by * at.Turn));
        }
        Assert.InRange(spun, 0.005, 0.5);
        Assert.True(Flying.Turn(at.Turn, ship.Turn).Length() < 0.01, "it comes out turned as it went in");
    }

    [Fact]
    public void Its_length_runs_along_the_tunnel()
    {
        var axis = Vector3D.Normalize(new Vector3D(1, 2, -3));
        Pose a = Flying.At(new Course(0, 0, 20, 84, 40, 1), 0, 0, Flying.Frame(axis), new Pose(default, Quaternion.Identity));
        Pose b = Flying.At(new Course(0, 0, 20, 84, 40, 1), 0, 10, Flying.Frame(axis), new Pose(default, Quaternion.Identity));
        Assert.True((b.At - a.At - axis * 10).Length() < 1e-4);
    }
}
