using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Client;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;
using Xunit.Abstractions;

namespace WormholeDrive.Tests;

/// <summary>
/// The Citizen tunnel's walls go by evenly (<see cref="Glide"/>), though how far along the ship is reaches the shader in whole steps: whole
/// trips through the plugin's own ride code, read back the way the shader reads them. (In one collection with <see cref="RideTests"/>: it
/// reads the tunnel the ride last made.)
/// </summary>
[Collection("Ride")]
public class GlideTests(ITestOutputHelper output)
{
    private const double Hair = 1 / 320.0; // radii: what is left out of where an end is in the gas
    private static readonly Vector3D Way = new(0, 0, -1);

    /// <summary>One time a ride was asked, and what the shader makes of the answer, in radii.</summary>
    /// <param name="Path">How far along it is told the ship is.</param>
    /// <param name="Eye">Where along the whole route the eye is: a wall, whose place on the route is its own, is seen from there.</param>
    /// <param name="Should">Where the eye is on it with nothing left out. NaN once they have crossed over to another ship.</param>
    /// <param name="End">How far ahead of the eye the end it shows is.</param>
    /// <param name="Near">How far off the nearest end is.</param>
    /// <param name="Aside">For a ship that flies the tunnel itself: how far the middle of the way is off the lane's line where the ship is.</param>
    private sealed record Seen(double Time, TunnelAnchor Anchor, float Size, double Path, double Eye, double Should, double End, double Near, double Aside)
    {
        public bool OnEnd => Anchor is TunnelAnchor.Entrance or TunnelAnchor.Exit;
    }

    /// <summary>A trip, and who is on it.</summary>
    private sealed record Trip(string Name, double Radius = 60, double ExitRadius = 60, double Seconds = 40, double Along = -12, double Up = 4)
    {
        public Course? Course { get; init; }
        public bool Still { get; init; }
        public bool Flies { get; init; }
        public bool Alone { get; init; }
        /// <summary>When they cross over to another ship in the tunnel, one that went in later.</summary>
        public double? CrossesAt { get; init; }
    }

    private static readonly Course Swaying = new(-150, 480, 40, 84, 40, 11) { SpeedIn = -20, SpeedOut = -30 };

    public static TheoryData<string> Trips => new(All.Select(t => t.Name));
    private static readonly Trip[] All =
    [
        new("straight down the lane"),
        new("a radius that can't be told to the hair", Radius: 47.3, ExitRadius: 47.3),
        new("out of a wider mouth", Radius: 47.3, ExitRadius: 80),
        new("a short trip", Seconds: 14),
        new("a swaying ship", Radius: 84, ExitRadius: 84) { Course = Swaying },
        new("a ship held steady, the tunnel sways round it", Radius: 84, ExitRadius: 84) { Course = Swaying, Still = true },
        new("a ship that flies the tunnel itself") { Flies = true },
        new("flying alone", Along: 0, Up: 0) { Alone = true },
        new("crossing over to another ship") { CrossesAt = 15 },
    ];

    private static List<Seen> Fly(bool citizen, Trip trip, IEnumerable<double> times)
    {
        const double half = 20, speed = 60;
        double radius = trip.Radius, deep = half + Doorway.Deep(radius), ahead = half + Doorway.Deep(trip.ExitRadius);
        MouthView entrance = new(new Vector3D(1e6, 2e5, -3e5), Way, radius), exit = new(new Vector3D(1e6, 2e5, -13e5), Way, trip.ExitRadius);
        MouthView? Mouths(long id) => id == 1 ? entrance : id == 2 ? exit : null;
        var ride = new RideView(new FieldMaterial { Citizen = citizen }, new SoundBoard(), null, 1f);
        TunnelView tunnel = TunnelView.Last!;
        Vector3D lane = TransitLanes.PositionOf(7), aboard = Way * trip.Along + new Vector3D(0, trip.Up, 0);
        double start = trip.Course?.Along(0, false) ?? 0;
        bool straight = trip.Course == null || (trip.Still && citizen);   // (neither the ship sways nor the tunnel round it: Citizen's way has its own winding)
        var news = new RideNews(9, 7, Way, 1, 2, -Way * deep, ahead, radius, trip.ExitRadius, speed, speed, 1000, trip.Seconds, 0)
            { Start = start, Still = trip.Still ? trip.Course : null, Flies = trip.Flies, Alone = trip.Alone };
        var flight = new Flight(trip.Seconds, radius, deep, ahead, speed, speed);
        var flown = trip.Flies ? new TunnelFlight(flight, radius, trip.ExitRadius, 9, 10, half) : null;
        ride.Board(new BoardingNews(1, half, true));
        ride.Tick(99.98, entrance.Stands + Way * deep + aboard, Mouths, out _);
        ride.Begin(news);
        var seen = new List<Seen>();
        double crossedAt = double.PositiveInfinity, later = 0;
        foreach (double t in times.TakeWhile(t => t < trip.Seconds + later - 0.02))
        {
            if (t >= trip.CrossesAt && double.IsInfinity(crossedAt))
            {
                (crossedAt, later) = (t, 5);
                ride.Begin(news with { Id = 10, Age = t - later, Changed = true });
            }
            double along = 100 * t + (trip.Course?.Along(t, false) ?? 0);
            Pose Ship(bool still) => Flying.At(trip.Course ?? Swaying, t, along, Flying.Frame(Way), new Pose(default, Quaternion.Identity), flown?.At(t), still);
            Vector3D Aboard(Pose ship) => lane + ship.At + Vector3D.Transform(aboard, ship.Turn);
            Pose stands = Ship(still: trip.Course == null || trip.Still);
            Vector3D line = lane + Way * along, eye = Aboard(stands);
            Assert.True(ride.Tick(100 + t, eye, Mouths, out _, new Pose(lane + stands.At, stands.Turn)));
            // As WormholePixel.hlsl has it: the eye in the box, z counting the gas; how far along; where the end is.
            Quaternion faces = Quaternion.Normalize(tunnel.Turned * Flying.Frame(tunnel.Axis));
            Vector3D InBox(Vector3D at) => Vector3D.Transform(at - tunnel.At, Quaternion.Inverse(faces)) / tunnel.Size * new Vector3D(1, 1, -1);
            double path = (tunnel.State & 0x3FFFF) / TunnelRoute.PathSteps, held = tunnel.Held, gas = tunnel.Anchor is TunnelAnchor.Entrance or TunnelAnchor.Exit ? held : 0;
            Vector3D e = InBox(eye), l = InBox(line);
            Vec2 bend = TunnelFlight.Axis(l.Z + gas, path / TunnelRoute.Speed, TunnelFlight.ShaderBend(held) * TunnelFlight.Lasting(path));
            // And with nothing left out: how far ahead of the ship's middle the eye is (the ship sways, or Classic's tunnel round it: that is one), and the trip's own sums.
            double age = t >= crossedAt ? t - later : t, fore = Vector3D.Dot(Aboard(Ship(still: straight)) - line, Way) / tunnel.Size;
            double begins = flight.At(age, 0, tunnel.Size).Origin(tunnel.Size) / tunnel.Size, flownTo = trip.Flies ? Math.Max(0, 6 * t + begins) : 6 * t;
            seen.Add(new Seen(t, tunnel.Anchor, tunnel.Size, path, path + e.Z + gas, t >= crossedAt ? double.NaN : flownTo + fore - begins, held - e.Z - gas,
                Math.Min(fore - flight.Entrance(age) / tunnel.Size, flight.Exit(age) / tunnel.Size - fore), trip.Flies ? Math.Max(Math.Abs(l.X - bend.X), Math.Abs(l.Y - bend.Y)) : 0));
        }
        return seen;
    }

    /// <summary>When a frame is drawn: evenly, or as frames come, some 8% early or late and now and then one that takes far longer.</summary>
    private static List<double> Frames(double seconds, double perSecond, bool uneven = false)
    {
        var random = new Random(5);
        var all = new List<double>();
        for (double t = 0; t < seconds; t += (!uneven ? 1 : random.NextDouble() < 0.01 ? 1.8 : 0.86 + 0.28 * random.NextDouble()) / perSecond)
            all.Add(t);
        return all;
    }

    /// <summary>
    /// What a move along the way is on a screen 2560 wide, in the game's own field of view (1.22 rad, up and down), of a wall so many radii from
    /// the eye: straight beside it, or 45 degrees ahead.
    /// </summary>
    private static double Pixels(double move, double away, bool ahead) => 720 / Math.Tan(0.61) * move * (ahead ? Math.Sqrt(2) : 1) / away;

    /// <summary>
    /// However often it is asked, and however unevenly, from one frame to the next a wall moves by just as much as the time between them asks
    /// for. (Classic's bridges and forks stand by the told steps still, as Citizen's walls did: they show what it was like.)
    /// </summary>
    [Theory]
    [InlineData(45), InlineData(60), InlineData(100), InlineData(144)]
    public void The_walls_move_by_as_much_as_the_time_asks_for(double perSecond)
    {
        foreach (bool uneven in new[] { false, true })
        {
            List<double> times = Frames(40, perSecond, uneven);
            static double[] Off(List<Seen> seen) => Enumerable.Range(1, seen.Count - 1).Where(i => seen[i].Near > 27)
                .Select(i => Math.Abs(seen[i].Eye - seen[i - 1].Eye - (seen[i].Should - seen[i - 1].Should))).ToArray();
            double[] was = Off(Fly(citizen: false, All[0], times)), now = Off(Fly(citizen: true, All[0], times));
            foreach (double away in new[] { 2.5, 5, 20 })
                foreach (bool ahead in new[] { false, true })
                    output.WriteLine($"{perSecond} a second{(uneven ? ", unevenly" : ""),-10}: a wall {away,4} radii off, {(ahead ? "45 degrees ahead" : "beside the eye"),-16} goes {Pixels(6 / perSecond, away, ahead),5:0.0} px a frame, "
                        + $"off by up to {Pixels(was.Max(), away, ahead),5:0.0} before ({Pixels(Math.Sqrt(was.Average(x => x * x)), away, ahead):0.0} on the whole), {Pixels(now.Max(), away, ahead):0.0000} now");
            Assert.True(Pixels(was.Max(), 2.5, false) > 5, "the steps can't be seen by this");
            Assert.True(Pixels(now.Max(), 2.5, true) < 0.01, $"a wall is {Pixels(now.Max(), 2.5, true):0.000} px off");
        }
    }

    /// <summary>
    /// On every kind of trip, from the first moment in the lane to the last: Citizen's walls stand where they should with nothing left out, but
    /// for what is Classic's of them near an end. Nor is anything else ever off by more than what is told leaves out, and so nothing jumps as the
    /// box goes from the entrance to the ship and from there to the exit (by the true radius there and the told one here, it was up to 0.05 radii).
    /// </summary>
    [Theory]
    [MemberData(nameof(Trips))]
    public void Every_wall_stands_where_it_should_at_both_ends_too(string name)
    {
        Trip trip = All.Single(t => t.Name == name);
        foreach (bool citizen in new[] { false, true })
        {
            List<Seen> seen = Fly(citizen, trip, Frames(60, 60));
            foreach (TunnelAnchor anchor in new[] { TunnelAnchor.Entrance, TunnelAnchor.ShipEntranceBehind, TunnelAnchor.ShipExitAhead, TunnelAnchor.Exit })
                Assert.Contains(seen, s => s.Anchor == anchor);
            foreach (Seen s in seen.Where(s => !double.IsNaN(s.Should)))
            {
                double most = 0.5 / TunnelRoute.PathSteps * (citizen ? 1 - Glide.Share(s.Near) : 1) + (s.OnEnd ? Hair : 0) + 1e-5;
                Assert.True(Math.Abs(s.Eye - s.Should) < most, $"{(citizen ? "Citizen" : "Classic")}, {s.Time:0.00} s: the walls are {s.Eye - s.Should:0.00000} off, {most:0.00000} at the most, an end {s.Near:0.0} away");
            }
        }
    }

    /// <summary>
    /// And it is the trip Classic flies: the same size, as far along, on the same anchor, the ends where they were to the hair, and the way of a ship
    /// that flies it itself right where that ship is.
    /// </summary>
    [Theory]
    [MemberData(nameof(Trips))]
    public void It_is_the_same_trip_and_the_ends_stay_where_they_are(string name)
    {
        Trip trip = All.Single(t => t.Name == name);
        List<Seen> classic = Fly(citizen: false, trip, Frames(60, 60)), citizen = Fly(citizen: true, trip, Frames(60, 60));
        Assert.Equal(classic.Count, citizen.Count);
        foreach ((Seen a, Seen b) in classic.Zip(citizen))
        {
            Assert.Equal((a.Time, a.Anchor, a.Size, a.Path), (b.Time, b.Anchor, b.Size, b.Path));
            if (trip.Still)
                continue;   // (Classic's tunnel sways round it, Citizen's doesn't)
            if (Math.Abs(a.End) < 100)
                Assert.True(Math.Abs(a.End - b.End) < (b.OnEnd ? 1e-6 : 2 * Hair), $"{b.Time:0.00} s: the end {a.End:0.0000} ahead is {b.End:0.0000} ahead");
            if (!b.OnEnd && b.Near > 27 && !trip.Flies)
                Assert.Equal(6 * b.Time, b.Eye - a.Eye + a.Path, 5);   // (also once they have crossed over to another ship)
            Assert.True(a.Aside < 1e-3 && b.Aside < 1e-3, $"{b.Time:0.00} s: the way is {b.Aside:0.0000} off the ship that flies it");
        }
    }

    [Fact]
    public void What_is_left_out_is_never_more_than_half_a_step()
    {
        for (double t = 0; t < 40; t += 0.0137)
        {
            double told = TunnelRoute.ToldPath(t, 3);
            Assert.Equal(told, (TunnelRoute.Pack(t, -7, 3) & 0x3FFFF) / TunnelRoute.PathSteps);
            Assert.Equal(TunnelRoute.Speed * t, told + TunnelRoute.LeftOut(t, 3), 9);
            Assert.InRange(TunnelRoute.LeftOut(t, 3), -0.5 / TunnelRoute.PathSteps, 0.5 / TunnelRoute.PathSteps);
        }
        Assert.Equal(0, TunnelRoute.LeftOut(12.3, 0));       // nothing along the way: nothing is told
        Assert.Equal(0, TunnelRoute.LeftOut(1e9, 3));        // past the furthest it can be told: it stands still there, and so does this
        Assert.Equal(0, TunnelRoute.LeftOut(-1, 3));
        Assert.Equal(0, TunnelRoute.LeftOut(double.NaN, 3));
    }

    /// <summary>With the ship, the box makes it good and the end is told so much further on; on an end the box stays, and it is told where in the gas that is.</summary>
    [Theory]
    [InlineData(TunnelAnchor.Entrance, -300, -14.2), InlineData(TunnelAnchor.ShipEntranceBehind, 70, -38), InlineData(TunnelAnchor.ShipExitAhead, 70, 38), InlineData(TunnelAnchor.Exit, 300, 14.2)]
    public void The_walls_are_put_right_and_the_end_stays(TunnelAnchor anchor, double along, double held)
    {
        const double radius = 60, left = 0.0117;
        var shape = new TunnelShape(anchor, along, held);
        TunnelShape glides = Glide.Of(shape, left, toEnd: 30, radius);
        Assert.Equal(anchor, glides.Anchor);
        Assert.Equal(-shape.Origin(radius) / radius + left, -glides.Origin(radius) / radius, 9);      // the ship's own place in the gas
        double End(TunnelShape s) => s.OnEnd ? s.Along : s.Along + s.Held * radius;
        Assert.Equal(End(shape), End(glides), 9);
        if (shape.OnEnd)
            Assert.Equal(shape.Along, glides.Along);
        // Where an end is near, what is seen is Classic's: nothing is moved, and it comes in without a step.
        Assert.Equal(shape, Glide.Of(shape, left, toEnd: 6, radius));
        Assert.Equal(shape, Glide.Of(shape, left, toEnd: -2, radius));
        for (double d = 0; d < 40; d += 0.1)
            Assert.InRange(Glide.Share(d + 0.1) - Glide.Share(d), 0, 0.008);
        Assert.Equal(1, Glide.Share(26));
    }
}
