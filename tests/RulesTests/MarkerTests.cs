using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Client;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>
/// The markers on the player's screen: they fade out as the player passes through the entrance's horizon (their seat, or the view
/// if that is through first), stay away all through the trip, and fade back in as the first of the two is through the exit's.
/// Whole trips are flown through the plugin's own ride code, frame by frame, as in RideTests (and in one collection with them:
/// a ride made here would be the last one made while they read theirs).
/// </summary>
[Collection("Ride")]
public class MarkerTests
{
    private const double Dt = 1 / 60.0;
    private static readonly Vector3D Way = new(0, 0, -1), Up = new(0, 1, 0), Right = new(1, 0, 0);

    // ---------------------------------------------------------------- the fade itself

    [Fact]
    public void All_of_them_show_until_the_player_goes_in()
    {
        var fade = new MarkerFade();
        Assert.Equal(1, fade.Drawn(0));
        fade.Tell(10, false);
        Assert.Equal(1, fade.Drawn(10.3));
        Assert.False(fade.Inside);
    }

    [Fact]
    public void They_fade_out_in_half_a_second_and_stay_out_for_as_long_as_the_player_is_in()
    {
        var fade = new MarkerFade();
        double last = 1;
        for (double t = 0; t < 20; t += Dt)
        {
            fade.Tell(100 + t, true);
            double now = fade.Drawn(100 + t);
            Assert.True(now <= last, $"they came back at {t:0.00} s");
            if (t >= MarkerFade.Seconds + Dt)
                Assert.True(now < 1e-9, $"still {now:0.000} at {t:0.00} s");
            last = now;
        }
        Assert.True(fade.Inside);
        var half = new MarkerFade();
        half.Tell(5, true);
        Assert.InRange(half.Drawn(5 + MarkerFade.Seconds / 2), 0.45, 0.55); // half way, half gone
    }

    [Theory]
    [InlineData(0.1), InlineData(0.25), InlineData(0.4), InlineData(3)]
    public void They_turn_back_from_wherever_they_had_got_to_without_a_jump(double inFor)
    {
        var fade = new MarkerFade();
        double last = 1, t = 0;
        for (; t < inFor; t += Dt)
        {
            fade.Tell(t, true);
            last = fade.Drawn(t);
        }
        for (; t < inFor + 2; t += Dt)
        {
            fade.Tell(t, false);
            double now = fade.Drawn(t);
            Assert.True(Math.Abs(now - last) <= 1.5 * Dt / MarkerFade.Seconds + 1e-9, $"a jump of {now - last:0.000} at {t:0.00} s");
            last = now;
        }
        Assert.Equal(1, last);
        Assert.Equal(1, fade.Drawn(inFor + Math.Min(inFor, MarkerFade.Seconds) + 3 * Dt)); // back as quickly as they went
    }

    /// <summary>Should the telling ever stop (a failure in the frame, the world closing), they come back by themselves.</summary>
    [Fact]
    public void Drawn_on_and_on_with_nobody_saying_anything_more_they_come_back()
    {
        var fade = new MarkerFade();
        double t = 0;
        for (; t < 2; t += Dt)
        {
            fade.Tell(t, true);
            fade.Drawn(t);
        }
        for (int i = 1; i < MarkerFade.Lapse; i++, t += Dt) // (drawn once already since the last word)
            Assert.Equal(0, fade.Drawn(t)); // a little while without a word is nothing
        Assert.True(fade.Inside);
        double lapsed = t;
        Assert.Equal(0, fade.Drawn(t), 6);
        Assert.False(fade.Inside);
        for (; t < lapsed + MarkerFade.Seconds + Dt; t += Dt)
            fade.Drawn(t);
        Assert.Equal(1, fade.Drawn(t));
        fade.Tell(t, true); // and they go again from there when told
        Assert.True(fade.Drawn(t + 0.3) < 0.5);
    }

    /// <summary>A long frame, as when the ship is moved, draws nothing in between: it brings nothing back.</summary>
    [Fact]
    public void A_long_frame_inside_brings_nothing_back()
    {
        var fade = new MarkerFade();
        fade.Tell(0, true);
        fade.Drawn(0);
        fade.Tell(1.5, true); // the next frame, a second and a half later
        Assert.Equal(0, fade.Drawn(1.5));
    }

    [Fact]
    public void Told_at_random_moments_they_never_jump()
    {
        var random = new Random(68);
        var fade = new MarkerFade();
        double t = 0, last = 1;
        bool inside = false;
        for (int i = 0; i < 20000; i++)
        {
            t += Dt * (0.5 + random.NextDouble());
            if (random.NextDouble() < 0.02)
                inside = !inside;
            if (random.NextDouble() < 0.97 || i % 500 < 40) // and now and then a while with no word at all
                fade.Tell(t, inside);
            double now = fade.Drawn(t);
            Assert.InRange(now, 0, 1);
            Assert.True(Math.Abs(now - last) <= 1.5 * (Dt * 1.5) / MarkerFade.Seconds + 1e-9, $"a jump of {now - last:0.000}");
            last = now;
        }
    }

    // ---------------------------------------------------------------- when the player is inside

    private sealed record Frame(double Time, bool Told, bool InLane, bool Out, bool Tunnel, bool Inside, double SeatIn, double ViewIn, double SeatOut);

    /// <param name="along">Where the view is: ahead of the ship's middle, in metres (below 0 behind it, a camera following the ship).</param>
    /// <param name="seat">Where the player's seat is, the same way; null where the game doesn't say.</param>
    private static List<Frame> Fly(double along, double up, double? seat, double half = 60, double radius = 60, double speed = 100, double seconds = 10, bool gate = false)
    {
        var entrance = new MouthView(new Vector3D(1e6, 2e5, -3e5), Way, radius);
        var exit = new MouthView(new Vector3D(1e6, 2e5, -3e5 - 1e6), Way, radius);
        MouthView? Mouths(long id) => id == 1 ? entrance : id == 2 ? exit : null;
        var ride = new RideView(new FieldMaterial(), new SoundBoard(), null, 1f);
        double deep = Doorway.Deep(radius), ahead = gate ? -(half + 10) : half + deep;
        Vector3D ship = entrance.Stands + Right * 6 - Way * (half + speed * 2);
        bool inLane = false, isOut = false, boarded = false;
        double takenIn = 0;
        var seen = new List<Frame>();
        for (double time = 100; time < 100 + 3 + seconds + 60; time += Dt)
        {
            // The server's part.
            if (!inLane && !isOut)
            {
                ship += Way * speed * Dt;
                double depth = Vector3D.Dot(ship - entrance.Stands, Way);
                if (!boarded && depth + half > -(speed + 25))
                {
                    boarded = true;
                    ride.Board(new BoardingNews(1, half, true));
                }
                if (depth >= half + deep)
                {
                    ride.Begin(new RideNews(9, 7, Way, 1, 2, entrance.Stands - ship, ahead, radius, radius, speed, speed, 1000, seconds, 0) { Middle = new Spot(0, 0, 3) });
                    (inLane, takenIn, ship) = (true, time, TransitLanes.PositionOf(7));
                }
            }
            else if (inLane && time - takenIn >= seconds)
                (inLane, isOut, ship) = (false, true, exit.Stands - Way * ahead);
            else if (isOut)
                ship += Way * speed * Dt;
            // The player's.
            Vector3D eye = ship + Way * along + Up * up;
            Vector3D? own = seat is { } s ? ship + Way * s + Up * 2 : null;
            bool alive = ride.Tick(time, eye, Mouths, out _, null, own);
            double In(Vector3D p) => Vector3D.Dot(p - entrance.Stands, Way);
            double OutOf(Vector3D p) => Vector3D.Dot(p - exit.Stands, Way);
            seen.Add(new Frame(time, boarded, inLane, isOut, ride.InTunnel, alive && ride.Inside, own is { } o1 ? In(o1) : double.NaN, In(eye), own is { } o2 ? OutOf(o2) : double.NaN));
            if (!alive)
                break;
        }
        return seen;
    }

    public static IEnumerable<object[]> Views() =>
        from v in new[] { (Name: "cockpit", Along: 50.0, Up: 4.0, Seat: (double?)50.0), ("third person", -110, 25, 50), ("far chase", -200, 40, 50),
            ("from ahead", 120, 20, 50), ("on foot at the stern", -48, 2, -50), ("seat unknown, cockpit", 50, 4, null), ("seat unknown, third person", -110, 25, null) }
        from speed in new[] { 20.0, 100, 300 }
        select new object[] { v.Name, v.Along, v.Up, v.Seat!, speed };

    [Theory, MemberData(nameof(Views))]
    public void From_the_first_through_the_entrance_until_the_first_through_the_exit(string view, double along, double up, double? seat, double speed)
    {
        _ = view;
        List<Frame> seen = Fly(along, up, seat, speed: speed);
        Assert.Contains(seen, f => f.InLane);
        Assert.Contains(seen, f => f.Out);
        foreach (Frame f in seen)
        {
            string at = $"at {f.Time - 100:0.00} s";
            if (f.InLane)
                Assert.True(f.Inside, $"markers in the lane, {at}");
            else if (!f.Told)
                Assert.False(f.Inside, $"away before the game knows of a trip, {at}"); // (nor is there a tunnel then)
            else if (!f.Out)
                Assert.True(f.Inside == (f.ViewIn > 0 || f.SeatIn > 0), $"going in, the view {f.ViewIn:0} m and the seat {f.SeatIn:0} m through, markers {(f.Inside ? "away" : "there")}, {at}");
            else
                // (Where the view is still in the tunnel, the tunnel is drawn round it: that is the view's side of the exit.)
                Assert.True(f.Inside == (f.Tunnel && !(f.SeatOut >= 0)), $"coming out, the view {(f.Tunnel ? "in" : "out")}, the seat {f.SeatOut:0} m out, markers {(f.Inside ? "away" : "there")}, {at}");
        }
        // Away once, for good, and back once.
        Assert.Equal(1, seen.Zip(seen.Skip(1)).Count(p => !p.First.Inside && p.Second.Inside) + (seen[0].Inside ? 1 : 0));
        Assert.False(seen[^1].Inside);
    }

    [Theory]
    [InlineData(50, 4), InlineData(-110, 25), InlineData(0, 0)]
    public void Out_of_a_station_gate_they_come_back_at_once(double along, double up)
    {
        List<Frame> seen = Fly(along, up, 0, half: 10, radius: 12.5, speed: 30, gate: true);
        Assert.All(seen.Where(f => f.InLane), f => Assert.True(f.Inside));
        Frame first = seen.First(f => f.Out);
        Assert.False(first.Inside); // put down in front of the gate, already out
    }

    /// <summary>With the camera following the ship, they go as the seat goes through, a good second before the camera does, and come back as it comes out.</summary>
    [Fact]
    public void Behind_the_ship_they_go_by_the_seat_not_the_camera()
    {
        List<Frame> seen = Fly(-110, 25, 50, speed: 100);
        double seatIn = seen.First(f => f.SeatIn > 0).Time, viewIn = seen.First(f => f.ViewIn > 0).Time;
        double seatOut = seen.First(f => f.Out && f.SeatOut >= 0).Time, viewOut = seen.First(f => f.Out && !f.Tunnel).Time;
        Assert.InRange(viewIn - seatIn, 1.5, 1.7);
        Assert.InRange(viewOut - seatOut, 1.5, 1.7);
        Assert.Equal(seatIn, seen.First(f => f.Inside).Time);
        Assert.Equal(seatOut, seen.Last(f => f.Inside).Time + Dt, 6);

        // And on the screen: going within a frame of the seat's crossing, gone half a second later, back the same way.
        var fade = new MarkerFade();
        var shown = seen.Select(f => { fade.Tell(f.Time, f.Inside); return (f.Time, Opacity: fade.Drawn(f.Time)); }).ToList();
        Assert.All(shown.Where(s => s.Time < seatIn), s => Assert.Equal(1, s.Opacity));
        Assert.True(shown.First(s => s.Time > seatIn).Opacity < 1);
        Assert.All(shown.Where(s => s.Time >= seatIn + MarkerFade.Seconds && s.Time < seatOut), s => Assert.Equal(0, s.Opacity));
        Assert.True(shown.First(s => s.Time > seatOut).Opacity > 0);
        Assert.All(shown.Where(s => s.Time >= seatOut + MarkerFade.Seconds), s => Assert.Equal(1, s.Opacity));
    }

    /// <summary>A view far behind the ship is still outside when the ship is taken in: in the lane they are away all the same.</summary>
    [Fact]
    public void A_view_left_behind_the_entrance_in_the_lane_has_none_either()
    {
        List<Frame> seen = Fly(-420, 40, null, half: 30, radius: 40, speed: 60);
        Assert.Contains(seen, f => f.InLane && !f.Tunnel); // (where the entrance is drawn falling back towards the view)
        Assert.All(seen.Where(f => f.InLane), f => Assert.True(f.Inside));
    }
}
