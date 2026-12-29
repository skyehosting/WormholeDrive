using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class ArrivalTests
{
    private static readonly WormholeConfig Rules = new();
    private static readonly Vector3D Far = new(3_000_000, 900_000, -1_500_000); // a ship out in open space

    public static TheoryData<string> Stations => [.. SurvivalWorld.Stations.Keys];

    /// <summary>A station as the server sees it: all its gates, its safe zone, and what else has come out there by now.</summary>
    private static Surroundings Round(string station, params (Vector3D, double)[] others)
    {
        List<GateFace> gates = SurvivalWorld.GatesAt(station).Select(g => new GateFace(g.Centre, g.Axis, g.Radius)).ToList();
        return new Surroundings(SurvivalWorld.Planets, [.. gates.Select(g => (g.Centre, g.Radius)), .. others], gates, [(SurvivalWorld.Stations[station], 200)]);
    }

    private static Arrival To(string station, double width, Random chance, GoalKind kind = GoalKind.Station) => new(new Goal(SurvivalWorld.Stations[station], kind, 200), 1.25 * width, width / 2, Rules, chance);

    /// <summary>The rules once more, in other words than the code has them: whatever is found holds to all of them.</summary>
    private static void Check(string station, ExitPlace place, double width, Surroundings around)
    {
        double radius = 1.25 * width;
        Vector3D goal = SurvivalWorld.Stations[station], from = place.Centre - goal;
        Assert.Equal(1, place.Axis.Length(), 9);
        for (double along = 0; along <= 2000; along += 20)
        {
            Vector3D at = place.Centre + place.Axis * along;
            foreach (PlanetReach p in around.Planets)
                Assert.True((at - p.Centre).Length() > p.GravityRadius + (along == 0 ? 1000 + radius : width / 2), $"{station}: in {p.Name}'s pull {along} m out");
            Assert.True((at - goal).Length() > 200 + width / 2, $"{station}: in its safe zone {along} m out");
        }
        Assert.True(from.Length() > 200 + radius);
        foreach (var (centre, other) in around.Taken)
            Assert.True((centre - place.Centre).Length() > Math.Max(300, 1.15 * (radius + other) + 20), $"{station}: too near another");
        foreach (GateFace gate in around.Gates)
        {
            Assert.True(Vector3D.Dot(place.Centre - gate.Centre, gate.Into) < 0 || (place.Centre - gate.Centre).Length() > 5000, $"{station}: behind a gate");
            double nearest = Enumerable.Range(0, 2001).Min(m => (place.Centre + place.Axis * m - gate.Centre) is var d && Math.Abs(Vector3D.Dot(d, gate.Into)) < 1 ? d.Length() : double.MaxValue);
            Assert.True(nearest > gate.Radius + width / 2, $"{station}: flies into a gate");
        }
        Assert.True(place.Way.Clears(1000 + radius - 0.01, around.Planets));
        Assert.True((place.Way.Exit - place.Centre).Length() < 1e-3);
    }

    /// <summary>What is found is always good; and where the sums of the design found room, so does this. (Its measure: features/design/work/shell.txt and above.txt.)</summary>
    [Theory]
    [MemberData(nameof(Stations))]
    public void Every_exit_at_every_station_keeps_all_the_rules(string station)
    {
        var chance = new Random(station.Length * 7 + station[0]);
        Surroundings around = Round(station);
        foreach (double width in new double[] { 10, 50, 100, 200, 400 })
        {
            Arrival arrival = To(station, width, chance);
            int found = 0, over = 0;
            for (int i = 0; i < 150; i++)
            {
                if (arrival.Around(Far, around) is { } near)
                {
                    Check(station, near, width, around);
                    Assert.Equal(Math.Max(1000, 300 + 1.25 * width), (near.Centre - SurvivalWorld.Stations[station]).Length(), 3);
                    found++;
                }
                if (arrival.Above(Far, around) is { } above)
                {
                    over++;
                    Check(station, above, width, around);
                    Assert.True((above.Centre - SurvivalWorld.Stations[station]).Length() < (station is "Vallis Reach" or "Dustspire Junction" ? 23_000 : 3000));
                }
            }
            if (station is "Vallation Station" or "Palatine Station" or "Caligo Station" or "Vallis Reach" or "Dustspire Junction")
                Assert.InRange(over, width < 400 ? 150 : 135, 150);
            bool none = station is "Vallis Reach" or "Dustspire Junction" || station == "Palatine Station" && width == 400;
            if (none)
                Assert.Equal(0, found);
            else if (station == "Vallation Station" && width == 400)
                Assert.InRange(found, 110, 150);
            else
                Assert.InRange(found, 145, 150);
        }
    }

    [Fact]
    public void Ten_ships_at_once_get_ten_places() // case 73, and Palatine, where it is tightest
    {
        foreach (string station in new[] { "Vallation Station", "Palatine Station", "Kemik Station" })
        {
            var chance = new Random(4);
            var taken = new List<(Vector3D, double)>();
            for (int i = 0; i < 10; i++)
            {
                Surroundings around = Round(station, [.. taken]);
                Arrival arrival = To(station, 50, chance);
                ExitPlace? place = arrival.Around(Far, around) ?? arrival.Above(Far, around);
                Assert.True(place != null, $"{station}: none for ship {i + 1}");
                Check(station, place!.Value, 50, around);
                taken.Add((place.Value.Centre, 62.5));
            }
        }
    }

    /// <summary>The nearest two straight ways come to each other, step by step.</summary>
    private static double Nearest(ExitPlace a, ExitPlace b)
    {
        double least = double.MaxValue;
        for (double s = 0; s <= 2000; s += 10)
        {
            Vector3D off = a.Centre + a.Axis * s - b.Centre;
            least = Math.Min(least, (off - b.Axis * Math.Clamp(Vector3D.Dot(off, b.Axis), 0, 2000)).Length());
        }
        return least;
    }

    [Fact]
    public void Ten_ships_that_arrive_together_do_not_fly_out_across_each_other()
    {
        int Crossings(string station, bool knowing)
        {
            var chance = new Random(11);
            var places = new List<ExitPlace>();
            int crossed = 0;
            for (int i = 0; i < 10; i++)
            {
                Surroundings around = Round(station, [.. places.Select(p => (p.Centre, 62.5))]) with { Ways = knowing ? [.. places.Select(p => new ExitWay(p.Centre, p.Axis, 62.5))] : [] };
                Arrival arrival = To(station, 50, chance);
                ExitPlace? place = arrival.Around(Far, around) ?? arrival.Above(Far, around);
                Assert.True(place != null, $"{station}: none for ship {i + 1}");
                Check(station, place!.Value, 50, around);
                crossed += places.Count(p => Nearest(p, place.Value) < 100);
                places.Add(place.Value);
            }
            return crossed;
        }
        // (At Palatine a planet leaves so little room that the tenth ship's way may cross others.)
        foreach (string station in SurvivalWorld.Stations.Keys.Where(s => s != "Palatine Station"))
            Assert.True(Crossings(station, true) == 0, station);
        int before = SurvivalWorld.Stations.Keys.Sum(s => Crossings(s, false)), now = SurvivalWorld.Stations.Keys.Sum(s => Crossings(s, true));
        Assert.True(before > 30 && now <= 4, $"{before} ways crossed, and {now} now");
    }

    [Fact]
    public void Where_every_way_out_crosses_another_there_is_a_place_all_the_same()
    {
        var walls = new List<ExitWay>();
        for (int i = -10; i <= 10; i++)
            for (int k = -10; k <= 10; k++)
                walls.Add(new ExitWay(Far + new Vector3D(i * 200, k * 200, -1000), new Vector3D(0, 0, 1), 100));
        var around = new Surroundings([], [], [], []) { Ways = walls };
        Assert.NotNull(new Arrival(new Goal(Far, GoalKind.Station, 200), 60, 25, Rules, new Random(2)).Around(default, around));
    }

    [Fact]
    public void A_point_is_reached_from_half_the_way_to_all_of_it()
    {
        var chance = new Random(6);
        var arrival = new Arrival(new Goal(Far, GoalKind.Point), 25, 10, Rules, chance);
        var empty = new Surroundings(SurvivalWorld.Planets, [], [], []);
        double least = double.MaxValue, most = 0;
        for (int i = 0; i < 500; i++)
        {
            double off = (arrival.Around(default, empty)!.Value.Centre - Far).Length();
            (least, most) = (Math.Min(least, off), Math.Max(most, off));
        }
        Assert.InRange(least, 500, 520);
        Assert.InRange(most, 980, 1000);
        Assert.Null(arrival.Above(default, empty)); // out there nothing is up
    }

    [Fact]
    public void A_zone_over_everything_round_a_point_leaves_no_place() => // case 80
        Assert.Null(new Arrival(new Goal(Far, GoalKind.Point), 25, 10, Rules, new Random(1)).Around(default, new Surroundings([], [], [], [(Far, 1100)])));

    [Fact]
    public void A_wide_zone_of_a_station_is_kept_out_of() // case 79
    {
        var arrival = new Arrival(new Goal(Far, GoalKind.Station, 2000), 25, 10, Rules, new Random(1));
        var around = new Surroundings([], [], [], [(Far, 2000)]);
        for (int i = 0; i < 100; i++)
        {
            ExitPlace place = arrival.Around(default, around)!.Value;
            Assert.Equal(2125, (place.Centre - Far).Length(), 3);
            for (double along = 0; along <= 2000; along += 10)
                Assert.True((place.Centre + place.Axis * along - Far).Length() > 2010);
        }
    }

    [Fact]
    public void On_the_ground_means_above_it() // case 75
    {
        PlanetReach kemik = SurvivalWorld.Planets[1];
        Vector3D ground = kemik.Centre + new Vector3D(0, 60_000, 0);
        var arrival = new Arrival(new Goal(ground, GoalKind.Point), 25, 10, Rules, new Random(1));
        var around = new Surroundings(SurvivalWorld.Planets, [], [], []);
        Assert.Null(arrival.Around(Far, around));
        ExitPlace place = arrival.Above(Far, around)!.Value;
        Assert.InRange((place.Centre - kemik.Centre).Length(), kemik.GravityRadius + 1025, kemik.GravityRadius + 1526);
        Assert.InRange((place.Centre - ground).Length(), 22_000, 22_700);
        Assert.True(Vector3D.Dot(place.Axis, new Vector3D(0, 1, 0)) > 0.1);
        Assert.InRange((Arrival.Reached(ground, 1025, around.Planets)!.Value - ground).Length(), 22_020, 22_030);
        Assert.NotNull(Arrival.WayTo(Far, ground, 1025, around.Planets));
        Assert.Equal(Far, Arrival.Reached(Far, 1025, around.Planets));
    }

    /// <summary>One jump towards it: within five kilometres of the point, facing on, never in a pull; and from every station to every other one gets there.</summary>
    [Fact]
    public void Legs_lead_from_every_station_to_every_other()
    {
        var chance = new Random(8);
        var space = new Surroundings(SurvivalWorld.Planets, [], [], []);
        const double Room = 1025;
        int most = 0;
        foreach (Vector3D start in SurvivalWorld.Stations.Values)
            foreach (Vector3D end in SurvivalWorld.Stations.Values.Where(e => e != start))
            {
                Vector3D at = Arrival.Reached(start, Room, SurvivalWorld.Planets)!.Value;
                int jumps = 0;
                while (true)
                {
                    WayRound way = Arrival.WayTo(at, end, Room, SurvivalWorld.Planets)!;
                    NextJump next = NextJump.To(way.Distance / 1000, Rules, towards: true);
                    jumps++;
                    if (next.Aim == JumpAim.Place)
                    {
                        Assert.NotEqual(InReach.TooFar, next.Reach);
                        break;
                    }
                    Vector3D point = way.At(next.Along * 1000);
                    ExitPlace leg = new Arrival(new Goal(point, GoalKind.Leg, 0, way.DirectionAt(next.Along * 1000)), 25, 10, Rules, chance).Around(at, space)!.Value;
                    Assert.InRange((leg.Centre - point).Length(), 0, 5000);
                    Assert.True(leg.Way.Distance / 1000 <= Rules.Drive.MaxKm);
                    Assert.True(Vector3D.Dot(leg.Axis, way.DirectionAt(next.Along * 1000)) > 0.93);
                    at = leg.Centre;
                }
                most = Math.Max(most, jumps);
            }
        Assert.Equal(8, most); // (14,578 km)
    }

    // The search, look by look.

    private static ExitSearch Search(string station, double width = 50, int seed = 2) => new(To(station, width, new Random(seed)), 100);

    [Fact]
    public void Silence_is_never_taken_for_clear() // case 77
    {
        ExitSearch search = Search("Tarnyx Station");
        Surroundings around = Round("Tarnyx Station");
        var seen = new List<ExitPlace>();
        double time = 100;
        while (search.Next(Far, around, time) is { } place)
        {
            seen.Add(place);
            Assert.False(search.Take(LookAnswer.Silent, default, around));
            time += ExitSearch.Patience;
        }
        Assert.True(search.Failed);
        Assert.InRange(time - 100, 20, 26);
        Assert.Equal(4, seen.Count);
        Assert.Equal(seen[0], seen[1]);                                                   // asked once more,
        Assert.Equal(1500, (seen[2].Centre - SurvivalWorld.Stations["Tarnyx Station"]).Length(), 3); // then further out
    }

    [Fact]
    public void Rock_everywhere_round_a_goal_ends_the_search() // case 76
    {
        foreach ((string station, int looks) in new[] { ("Tarnyx Station", 5), ("Vallation Station", 7), ("Vallis Reach", 2) })
        {
            ExitSearch search = Search(station);
            int asked = 0;
            while (search.Next(Far, Round(station), 101) != null)
            {
                asked++;
                Assert.False(search.Take(LookAnswer.NoRoom, default, Round(station)));
            }
            Assert.Equal(looks, asked);
            Assert.True(search.Failed);
        }
    }

    [Fact]
    public void A_place_that_turns_out_to_lie_in_a_zone_is_not_taken()
    {
        ExitSearch search = Search("Tarnyx Station");
        Surroundings before = Round("Tarnyx Station");
        ExitPlace place = search.Next(Far, before, 100)!.Value;
        // Loaded, a base stands there that nobody knew of.
        Surroundings after = before with { Zones = [.. before.Zones, (place.Centre + new Vector3D(0, 150, 0), 200)] };
        Assert.False(search.Take(LookAnswer.Clear, default, after));
        Assert.True(search.Next(Far, after, 101) is { } other && other.Centre != place.Centre);
        // Nor one that was moved into the pull of a planet.
        ExitSearch near = Search("Vallation Station");
        ExitPlace edge = near.Next(Far, Round("Vallation Station"), 100)!.Value;
        PlanetReach verdure = SurvivalWorld.Planets[0];
        Vector3D down = Vector3D.Normalize(verdure.Centre - edge.Centre) * ((edge.Centre - verdure.Centre).Length() - verdure.GravityRadius - 1000);
        Assert.False(near.Take(LookAnswer.Clear, down, Round("Vallation Station")));
    }

    /// <summary>Somebody parked, or built, where an exit waits unseen: it opens at the nearest clear place, still within a kilometre and by all the rules.</summary>
    [Fact]
    public void An_unseen_exit_moves_out_of_the_way()
    {
        Surroundings around = Round("Vallation Station");
        var chance = new Random(3);
        Arrival arrival = To("Vallation Station", 50, chance);
        for (int i = 0; i < 50; i++)
        {
            ExitPlace place = arrival.Around(Far, around)!.Value;
            // Clear still: it stays, to the last digit.
            var still = new ExitMove(place.Centre, place.Axis, arrival, chance);
            Assert.Equal(place.Centre, still.Next(around));
            still.Take(LookAnswer.Clear, new Vector3D(0.001, 0, 0), around);
            Assert.True(still.Done);
            Assert.Equal(place.Centre, still.Centre);
            // A ship is there: another place, looked at too.
            var moved = new ExitMove(place.Centre, place.Axis, arrival, chance);
            moved.Next(around);
            moved.Take(LookAnswer.NoRoom, default, around);
            Vector3D next = moved.Next(around)!.Value;
            moved.Take(LookAnswer.Clear, default, around);
            Assert.True(moved.Done);
            Assert.Equal(next, moved.Centre);
            Assert.InRange((next - place.Centre).Length(), 150, 1000);
            Assert.True(arrival.Fine(next, place.Axis, around));
            // No room anywhere, or no answer: it opens where it was to.
            foreach (LookAnswer answer in new[] { LookAnswer.NoRoom, LookAnswer.Silent })
            {
                var stuck = new ExitMove(place.Centre, place.Axis, arrival, chance);
                int looks = 0;
                while (stuck.Next(around) != null)
                {
                    looks++;
                    stuck.Take(answer, default, around);
                }
                Assert.InRange(looks, 1, 4);
                Assert.Equal(place.Centre, stuck.Centre);
            }
        }
    }

    /// <summary>The ship drifts while its exit is looked for: way and distance are those from where it opens. The exit stays. (Case 83.)</summary>
    [Fact]
    public void The_way_is_that_of_the_moment_it_opens()
    {
        ExitSearch search = Search("Vallis Reach");
        Surroundings around = Round("Vallis Reach");
        ExitPlace place = search.Next(Far, around, 100)!.Value;
        Assert.True(search.Take(LookAnswer.Clear, new Vector3D(10, 0, 0), around));
        Vector3D exit = search.Place!.Value.Centre;
        Assert.Equal(place.Centre + new Vector3D(10, 0, 0), exit);
        Vector3D drifted = Far + new Vector3D(-20_000, 900_000, 0);
        WayRound way = search.Way(drifted, around)!;
        Assert.Equal(drifted, way.Entrance);
        Assert.True((exit - way.Exit).Length() < 1e-3);
        Assert.NotEqual(place.Way.Distance, way.Distance, 0.0);
        // Drifted into the edge of the pull: there is no way from there.
        Assert.Null(search.Way(SurvivalWorld.Planets[0].Centre + new Vector3D(0, 81_500, 0), around));
    }
}
