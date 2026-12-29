using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Client;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>A tunnel is shut on the ships in it, and an opening forms for each to come out through.</summary>
[Collection("Ride")]
public class ShutExitTests
{
    private const double Dt = 1 / 60.0;
    private static readonly Vector3D Way = new(0, 0, -1);

    [Theory]
    [InlineData(0, 0), InlineData(-3, 0), InlineData(0.2, 1), InlineData(1, 1), InlineData(3, 3), InlineData(10, 10), InlineData(60, 10), InlineData(double.NaN, 3)]
    public void How_long_the_openings_take_is_nothing_or_one_to_ten_seconds(double asked, double taken) =>
        Assert.Equal(taken, new WormholeConfig { ShutdownExitSeconds = asked }.Sane().ShutdownExitSeconds);

    [Fact]
    public void Nobody_waits_longer_for_the_new_opening_than_for_the_old()
    {
        Assert.True(DropSpots.Drops(riding: true, 3, opens: 3));
        Assert.True(DropSpots.Drops(riding: true, 3, opens: 1));
        Assert.False(DropSpots.Drops(riding: true, 2.9, opens: 1));
        Assert.False(DropSpots.Drops(riding: true, 7.9, opens: 8));
        Assert.False(DropSpots.Drops(riding: false, 60, opens: 3));
    }

    [Theory]
    [InlineData(1, 60), InlineData(20, 60), InlineData(100, 60), InlineData(119, 60), InlineData(4, 5)]
    public void Everybody_fits_their_own_opening_and_none_is_wider_than_it_needs(double width, double tunnel)
    {
        double radius = DropSpots.Opening(width, tunnel);
        Assert.True(radius > width / 2);
        Assert.True(radius <= Math.Max(10, 1.25 * width));
        Assert.True(radius <= tunnel || radius <= 0.6 * width);
    }

    /// <summary>The ship is where it was, going as fast as it did, in the moment its trip becomes a shorter one; and never does it have to leap after that.</summary>
    [Fact]
    public void Cut_short_it_flies_on_from_where_it_is()
    {
        foreach (double seconds in new[] { 10.0, 25, 120 })
            foreach (double left in new[] { 1.0, 3, 10 })
                foreach (double at in new[] { 0.4, 2, 5, 8, 20, 100 })
                    foreach (bool free in new[] { false, true })
                    {
                        if (seconds - at < Math.Max(3, left))
                            continue;
                        Course was = new Course(-150, 420, seconds, 60, 30, 5) { SpeedIn = -40, SpeedOut = 60 }, now = was.CutShort(at, left);
                        string which = $"{seconds} s, shut at {at}, {left} s to go, free {free}";
                        // (A second before the end nothing more is as it was: swaying stops, and it takes up the speed it comes out with.)
                        Assert.True(Math.Abs(now.Along(at, free) - was.Along(at, free: false)) < 3, which);
                        Assert.True(Math.Abs(now.Sway(at).Across - was.Sway(at).Across) < 4, which);
                        Assert.Equal(at + left, now.Seconds);
                        double last = now.Along(at, free);
                        for (double t = at + Dt; t <= at + left; t += Dt)
                        {
                            double next = now.Along(t, free);
                            Assert.True(Math.Abs(next - last) < 6 * Dt * 100, $"{which}: {(next - last) / Dt:0} m/s at {t:0.00}");
                            last = next;
                        }
                        Assert.Equal(now.CutShort(at, left), now); // (told twice it is the same)
                    }
    }

    /// <summary>All in a tunnel are cut short in the same moment: they still never touch, whoever is coming up to the others just then.</summary>
    [Theory]
    [InlineData(4, 3), InlineData(6, 3), InlineData(9, 3), InlineData(9, 1), InlineData(10, 10), InlineData(30, 5)]
    public void Those_who_are_cut_short_together_never_touch(double shut, double left)
    {
        double[] half = [40, 8, 50, 10, 30], starts = [0, 1.5, 3, 3.5, 5];
        var inside = new List<(double Start, double Half, Course Course, Bubble Bubble)>();
        for (int i = 0; i < half.Length && starts[i] < shut; i++)
        {
            Bubble bubble = Bubble.Round([.. Enumerable.Range(0, 9).Select(k => (new Vector3D(0, 0, half[i] * (k - 4) / 4.5), half[i] / 6))]);
            inside.Add((starts[i], half[i], Course.Join(inside.Select(s => (s.Course, s.Bubble)).ToList(), bubble, 60, 84, half[i], i * 17, i % 3 * 60 - 60, i % 4 * 40 - 50), bubble));
        }
        for (double now = shut; now < shut + left; now += 0.05)
        {
            List<Vector3D> at = inside.Select((s, i) =>
            {
                Course course = s.Course.CutShort(shut - s.Start, left);
                (double x, double y) = course.Sway(now - s.Start);
                return new Vector3D(x, y, course.Along(now - s.Start, free: i == 0));
            }).ToList();
            for (int i = 0; i < inside.Count; i++)
                for (int j = i + 1; j < inside.Count; j++)
                    Assert.False(inside[i].Bubble.Touches(inside[j].Bubble, at[j] - at[i]), $"{i} and {j} touch at {now:0.00}");
        }
    }

    /// <summary>A game that knows how long an opening takes sees it from its beginning; an older one sees it further on, and both see it whole in the same moment and closing in the same moment.</summary>
    [Theory]
    [InlineData(1), InlineData(3), InlineData(10)]
    public void An_older_game_sees_a_quick_opening_whole_at_the_right_moment(double opens)
    {
        var cycle = new MouthCycle(30, opens, double.PositiveInfinity, MouthCycle.ShipClosingSeconds, 7);
        double shown = 0.4;
        News? got = News.Parse(new News { Mouth = new MouthNews(5, default, Way, 30, MouthKind.Exit, shown + MouthNews.Ahead(opens), double.PositiveInfinity, 7) { Opening = opens } }.ToJson());
        MouthNews told = got!.Mouth!, mine = told.AsItIs();
        Assert.Equal((shown, opens), (Math.Round(mine.Age, 9), mine.Opening));
        MouthCycle old = MouthCycle.Standard(30, told.ClosesAt, 7);
        double toFormed = opens - shown;
        Assert.Equal(MouthPhase.Open, old.PhaseAt(told.Age + toFormed + 1e-6));
        Assert.Equal(1, cycle.Stage(mine.Age + toFormed + 1e-6), 6);
        Assert.True(old.Stage(told.Age + toFormed - 0.1) < 1);
        // It closes at 12 s of its own.
        double closes = 12 + MouthNews.Ahead(opens);
        old.ClosesNowAt(closes);
        cycle.ClosesNowAt(closes - MouthNews.Ahead(told.Opening));
        foreach (double later in new[] { 11.0, 12.5, 15, 21 })
            Assert.Equal(cycle.Stage(later), old.Stage(later + MouthNews.Ahead(opens)), 9);
    }

    [Fact]
    public void An_opening_like_any_other_is_told_as_it_always_was()
    {
        var news = new MouthNews(5, default, Way, 30, MouthKind.Exit, 2, 40, 7);
        Assert.Equal(news, news.AsItIs());
        Assert.DoesNotContain("Opening", new News { Mouth = news }.ToJson());
    }

    [Fact]
    public void Its_new_number_keeps_its_way_through_the_tunnel()
    {
        foreach (long id in new long[] { 1, 15, 16, 4711, 1L << 30 })
        {
            Assert.NotEqual(id, RideNews.Again(id));
            Assert.Equal(id & 15, RideNews.Again(id) & 15);
        }
        Assert.Equal(5, Enumerable.Range(1, 5).Select(i => RideNews.Again(i)).Distinct().Count());
    }

    /// <summary>What a player sees whose tunnel is shut: a flash in that very frame and no other, always a tunnel round them, and an end that comes up and is where the ship comes out.</summary>
    [Theory]
    [InlineData(30, 12, 3), InlineData(30, 1, 3), InlineData(30, 20, 1), InlineData(120, 60, 10), InlineData(10, 6.5, 3), InlineData(60, 4, 3)]
    public void The_player_comes_out_through_the_new_opening(double seconds, double shut, double opens)
    {
        const double half = 40, speed = 80, radius = 60, small = 25;
        double takenDeep = half + Doorway.Deep(radius), ahead = half + Doorway.Deep(small);
        var entrance = new MouthView(new Vector3D(1e6, 2e5, -3e5), Way, radius);
        var exit = new MouthView(new Vector3D(1e6, 2e5, -9e5), Way, small);
        MouthView? Mouths(long id) => id == 1 ? entrance : id == 3 ? exit : null; // (2, the old exit, never opened)
        var ride = new RideView(new FieldMaterial(), new SoundBoard(), null, 1f);
        TunnelView tunnel = TunnelView.Last!;
        RideNews first = new(9, 7, Way, 1, 2, -Way * takenDeep, takenDeep, radius, radius, speed, speed, 1000, seconds, 0),
            second = first with { Id = RideNews.Again(9), Exit = 3, ExitRadius = small, Ahead = ahead, Seconds = shut + opens, Age = shut, Changed = true, Shut = true };
        ride.Board(new BoardingNews(1, half, true));
        for (double d = 1; d > 0; d -= Dt)
            ride.Tick(100 - d, entrance.Stands + Way * (takenDeep - speed * d), Mouths, out _, new Pose(entrance.Stands + Way * (takenDeep - speed * d), Quaternion.Identity));
        ride.Begin(first);
        int cuts = 0;
        bool told = false;
        double toEnd = double.NaN;
        for (int i = 0; i * Dt < shut + opens; i++)
        {
            double t = i * Dt;
            bool now = !told && t >= shut;
            told |= now;
            if (now)
                ride.Begin(second with { Age = t });
            Vector3D ship = TransitLanes.PositionOf(7) + Way * speed * t;
            Assert.True(ride.Tick(100 + t, ship, Mouths, out RideFrame frame, new Pose(ship, Quaternion.Identity)));
            Assert.True(tunnel.Shown, $"no tunnel at {t:0.00}");
            Assert.Equal(now, frame.Cut);
            Assert.False(ride.OutAlone);
            cuts += frame.Cut ? 1 : 0;
            Assert.Null(ride.Asking);
            if (t > shut + 0.1)
                Assert.True(double.IsNaN(toEnd) || ride.InLaneNow!.Value.Exit < toEnd, "the end comes up all the while");
            toEnd = t > shut ? ride.InLaneNow!.Value.Exit : double.NaN;
        }
        Assert.Equal(1, cuts);
        Assert.InRange(toEnd, ahead - 1, ahead + 3 * speed * Dt);
        Assert.Equal(TunnelAnchor.Exit, tunnel.Anchor);
        // Let out behind it, and on through it.
        Vector3D at = exit.Stands - Way * ahead;
        double from = 100 + shut + opens;
        bool crossed = false;
        for (int i = 0; i < 60 * 4; i++, at += Way * speed * Dt)
        {
            ride.Emerging = true;
            bool goes = ride.Tick(from + i * Dt, at, Mouths, out RideFrame frame, new Pose(at, Quaternion.Identity));
            Assert.True(!goes || ride.OutAlone);
            bool behind = Vector3D.Dot(at - exit.Stands, Way) < -1;
            Assert.True(!behind || tunnel.Shown, "in the tunnel until the eyes are through the opening");
            crossed |= frame.Crossed;
        }
        Assert.True(crossed);
        Assert.False(tunnel.Shown);
        ride.Dispose();
    }

    /// <summary>
    /// Two in a tunnel that is shut on them, each let out through an opening of its own: beside the player's, or far behind it. In the tunnel the other's
    /// picture never stands in the player's ship; and as the player is out all are drawn where they are (<see cref="RideView.OutAlone"/>), from then on.
    /// </summary>
    [Theory]
    [InlineData(-70, 130, 0, 0), InlineData(-70, 130, 0, 0.05), InlineData(70, 130, 0, -0.05), InlineData(-70, 0, -2_000, 0), InlineData(70, 0, 2_000, 0.3), InlineData(-70, 0, -170_000, 0), InlineData(70, 0, 170_000, 0.05), InlineData(-70, 130, 0, 2)]
    public void Whoever_comes_out_elsewhere_is_drawn_where_they_are(double along, double beside, double further, double later)
    {
        const double speed = 80, half = 8, radius = 60, small = 12, shut = 9, opens = 3, seconds = 40, cruise = 100;
        double deep = half + Doorway.Deep(radius), ahead = half + Doorway.Deep(small);
        var entrance = new Way(new Vector3D(1e6, 2e5, -3e5), Way);
        var mine = new Way(new Vector3D(1e6, 2e5, -9e5), Way);
        var its = new Way(mine.Middle + new Vector3D(beside, 0, 0) + Way * further, Way);
        Vector3D aside = new(20, 0, 0), home = TransitLanes.PositionOf(7);
        Bubble bubble = Bubble.Round([.. Enumerable.Range(0, 5).Select(k => (new Vector3D(0, 0, (k - 2) * 4.0), 3.0))]);
        var fly = new FlyOn<string>();
        var ship = new Dictionary<string, (double Taken, Course Course)>();
        double since = double.NaN, wide = radius;
        for (int i = 0; i < 60 * 30; i++)
        {
            double now = i * Dt, mineIn = 2 + deep / speed;
            Sighted See(string who)
            {
                (double off, Way way, double shift, double late) = who == "me" ? (0.0, mine, -10.0, 0.0) : (along, its, 10.0, later);
                double z = speed * (now - 2) + off, taken = mineIn - off / speed, end = Math.Max(mineIn, taken) is var t0 && taken < shut ? shut + opens + late : 0;
                if (z < deep)
                    return new Sighted(entrance.Middle + Way * z + aside * Math.Sign(shift), Way * speed, now, half, 5);
                if (!ship.ContainsKey(who))
                {
                    since = double.IsNaN(since) ? now : since;
                    ship[who] = (now, Course.Join(ship.Values.Select(s => (s.Course, bubble)).ToList(), bubble, seconds, radius, half, 3, speed - cruise, speed - cruise));
                }
                (double at, Course course) = ship[who];
                if (now >= end)
                    return new Sighted(way.Middle + Way * (speed * (now - end) - ahead), Way * speed, now, half, 5);
                if (now >= shut)
                    course = course.CutShort(shut - at, end - shut);
                double Along(double t) => cruise * (t - since) + course.Along(t - at, false);
                return new Sighted(home + Way * Along(now), Way * ((Along(now) - Along(now - Dt)) / Dt), now, half, 5);
            }
            if (now >= shut + opens)
            {
                fly.Forget(); // (ShipsFlyOn, told so by WormholeClient)
                Assert.Null(fly.Of("it"));
                Assert.False(fly.HoldsExit);
                break;
            }
            Sighted self = See("me"), other = See("it");
            bool lane = self.Lane >= 0, cut = now >= shut;
            double took = lane ? ship["me"].Taken : double.NaN, total = cut ? shut + opens - took : seconds;
            if (lane)
                wide += ((cut ? small : radius) - wide) * (1 - Math.Exp(-Dt * 2.5));
            Way line = lane ? new Way(home, Way) : entrance;
            var flight = lane ? new Flight(total, radius, deep, ahead, speed, speed) : null;
            fly.Step(now, "me", new Onlooker(self, line)
            {
                Entrance = entrance, Radius = radius, Wide = lane ? wide : radius, Aboard = true, EyesIn = lane, Exit = cut ? mine : null, ExitRadius = cut ? small : radius,
                Seconds = lane ? total : double.NaN, Left = lane ? total - (now - took) : double.NaN, SpeedOut = speed, Ahead = lane ? ahead : 0,
                Place = lane && !cut ? -aside : null, ExitDrawn = flight?.Exit(now - took) ?? double.PositiveInfinity, EntranceDrawn = flight?.Entrance(now - took) ?? double.NaN,
            }, [("it", other)]);
            if (fly.Of("it") is not { } picture)
                continue;
            Vector3D from = picture.Now.Of(other.At) - self.At;
            Assert.True(Math.Abs(from.Z) > 2 * half - 1 || new Vector3D(from.X, from.Y, 0).Length() > 2 * 5 - 1, $"in the player's ship at {now:0.00}: {from.X:0.0} {from.Z:0.0}");
        }
        Assert.False(fly.Any);
    }
}
