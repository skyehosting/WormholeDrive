using System.Text.Json;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class WayRoundTests
{
    private const double Room = 1000 + 62.5; // the rules' margin, and half an opening for a ship 50 m wide

    private static WayRound? Find(Vector3D from, Vector3D to, double room = Room) => WayRound.Find(from, to, room, SurvivalWorld.Planets);

    [Fact]
    public void A_straight_way_gives_todays_numbers_to_the_last_digit()
    {
        var chance = new Random(5);
        for (int i = 0; i < 500; i++)
        {
            Vector3D from = SurvivalWorld.Direction(chance) * 9e6 * chance.NextDouble(), to = from + SurvivalWorld.Direction(chance) * (1e4 + 2e6 * chance.NextDouble());
            JumpPath today = JumpPath.Between(from, to);
            foreach (WayRound way in new[] { today, WayRound.Straight(from, to), WayRound.Along(from, to, null), WayRound.Along(from, to, []) })
            {
                Assert.Equal((today.Entrance, today.Exit, today.Distance, today.Direction), (way.Entrance, way.Exit, way.Distance, way.Direction));
                foreach (double share in new[] { -1, 0, 0.43, 0.999, 1, 7 })
                    Assert.Equal((today.At(today.Distance * share), today.Direction), (way.At(today.Distance * share), way.DirectionAt(today.Distance * share)));
                Assert.Empty(way.Bends);
            }
        }
        var ahead = new JumpPath(new Vector3D(1, 2, 3), new Vector3D(3, 1, 2), 1_234_567);
        var old = new Voyage(ahead, 10, 1e5, 6, 2, 1.5);
        Assert.Equal(ahead.At(ahead.Distance * Math.Clamp((15.1 - 10) / old.Seconds, 0, 1)), old.PositionAt(15.1));
        Assert.Equal(ahead.Direction, old.DirectionAt(15.1));
    }

    [Fact]
    public void With_nothing_in_between_it_is_straight()
    {
        WayRound way = Find(new Vector3D(6_000_000, 0, -5_000_000), new Vector3D(6_100_000, 0, -4_000_000))!;
        Assert.Empty(way.Bends);
        Assert.True(way.Clears(Room, SurvivalWorld.Planets));
    }

    [Fact]
    public void Round_one_planet_it_is_as_long_as_a_string_pulled_tight()
    {
        var planet = new PlanetReach("Ball", default, 100_000 - 25); // (a bend keeps 25 m more)
        WayRound way = WayRound.Find(new Vector3D(-200_000, 0, 0), new Vector3D(300_000, 0, 0), 0, [planet])!;
        double tangents = Math.Sqrt(4e10 - 1e10) + Math.Sqrt(9e10 - 1e10), arc = 1e5 * (Math.PI - Math.Acos(1 / 2.0) - Math.Acos(1 / 3.0));
        Assert.Equal(tangents + arc, way.Distance, 3);
        Assert.Single(way.Bends);
        Assert.Equal(new Vector3D(300_000, 0, 0), way.At(1e9));
        Assert.True(way.Clears(0, [planet]));
    }

    /// <summary>From anywhere to anywhere beside the stations near planets: never in a pull, no jump in place or direction, and no shorter than straight.</summary>
    [Fact]
    public void A_bent_way_never_touches_a_pull_and_never_jumps()
    {
        var chance = new Random(11);
        int bent = 0, asked = 0;
        foreach (string name in SurvivalWorld.BesidePlanets)
            foreach (double far in new[] { 300e3, 1000e3, 1900e3 })
                for (int i = 0; i < 60; i++)
                {
                    Vector3D ship = SurvivalWorld.Stations[name] + SurvivalWorld.Direction(chance) * far, goal = default;
                    for (int k = 0; k < 400 && !SurvivalWorld.Free(goal = SurvivalWorld.Stations[name] + SurvivalWorld.Direction(chance) * (name is "Vallis Reach" or "Dustspire Junction" ? 25_000 : 1500), Room); k++) { }
                    if (!SurvivalWorld.Free(ship, Room) || !SurvivalWorld.Free(goal, Room))
                        continue;
                    asked++;
                    WayRound? way = Find(ship, goal);
                    Assert.True(way != null, $"no way to {name} from {far / 1000} km");
                    double straight = (goal - ship).Length();
                    Assert.InRange(way!.Distance, straight - 1e-6, straight + 60_000);
                    Assert.InRange(way.Bends.Count, 0, WayRound.MostBends);
                    if (way.Bends.Count == 0)
                        continue;
                    bent++;
                    Assert.True(way.Clears(Room, SurvivalWorld.Planets));
                    Assert.Equal(ship, way.At(0));
                    Assert.True((goal - way.At(way.Distance)).Length() < 0.01);
                    double step = way.Distance / 5000;
                    Vector3D was = way.At(0), going = way.DirectionAt(0);
                    for (int k = 1; k <= 5000; k++)
                    {
                        Vector3D at = way.At(step * k), heading = way.DirectionAt(step * k);
                        Assert.True(SurvivalWorld.Free(at, Room - 0.02), $"in a pull at {k / 50.0}%");
                        double moved = (at - was).Length();
                        Assert.InRange(moved, 0.99 * step, step + 1e-3);              // as far along as it says, and no further
                        Assert.Equal(1, heading.Length(), 9);
                        Assert.True((heading - going).Length() <= step / 27_000 + 1e-6, $"{name} {far} bend of {(heading - going).Length()} at {k / 50.0}%: {way.Bends.Count} bends {string.Join("; ", way.Bends.Select(b => $"r {((Vector3D)b.From - b.Centre).Length():0} arc {((Vector3D)b.From - b.To).Length():0}"))} step {step}");   // turning no faster than round the smallest of them
                        Assert.True(Vector3D.Dot((at - was) / moved, heading) > 0.99);
                        (was, going) = (at, heading);
                    }
                }
        Assert.InRange(bent, asked / 5, asked);
    }

    [Fact]
    public void Between_neighbours_there_is_always_a_way()
    {
        // The twelve ways of features/design/work/strings.txt, from beside one station to beside or above the next.
        var chance = new Random(3);
        foreach (string a in SurvivalWorld.BesidePlanets)
            foreach (string b in SurvivalWorld.BesidePlanets.Where(b => b != a && (SurvivalWorld.Stations[a] - SurvivalWorld.Stations[b]).Length() < 2e6))
            {
                List<Vector3D> Beside(string name)
                {
                    var spots = new List<Vector3D>();
                    double far = name is "Vallis Reach" or "Dustspire Junction" ? 23_000 : 1500;
                    while (spots.Count < 8)
                        if (SurvivalWorld.Stations[name] + SurvivalWorld.Direction(chance) * far is var at && SurvivalWorld.Free(at, Room))
                            spots.Add(at);
                    return spots;
                }
                foreach (Vector3D from in Beside(a))
                    foreach (Vector3D to in Beside(b))
                    {
                        WayRound? way = Find(from, to);
                        Assert.True(way is { Bends.Count: > 0 }, $"{a} to {b}");
                        Assert.InRange(way!.Distance, 110e3, 235e3);
                    }
            }
    }

    [Fact]
    public void Two_planets_standing_together_are_passed_on_the_side_that_is_free()
    {
        // The short way round the first runs into the second: then it goes the long way.
        PlanetReach first = new("First", default, 100_000), second = new("Second", new Vector3D(0, 180_000, 0), 90_000);
        WayRound way = WayRound.Find(new Vector3D(-300_000, 20_000, 0), new Vector3D(300_000, 20_000, 0), 1000, [first, second])!;
        Assert.True(way.Clears(1000, [first, second]));
        Assert.True(way.At(way.Distance / 2).Y < -100_000);
    }

    [Fact]
    public void There_is_none_from_or_to_a_place_in_a_pull()
    {
        Vector3D inside = SurvivalWorld.Stations["Vallis Reach"], outside = new(5_000_000, 0, 0);
        Assert.Null(Find(inside, outside));
        Assert.Null(Find(outside, inside));
        Assert.Null(Find(outside, outside));
    }

    [Fact]
    public void A_ship_right_at_the_edge_still_gets_a_way_out()
    {
        PlanetReach planet = new("Ball", default, 100_000);
        WayRound way = WayRound.Find(new Vector3D(101_000.001, 0, 0), new Vector3D(-400_000, 0, 0), 1000, [planet])!;
        Assert.True(way.Clears(1000, [planet]));
        Assert.Single(way.Bends);
    }

    /// <summary>The save keeps the bends: after a restart the ship is on the same way, at the same place.</summary>
    [Fact]
    public void A_note_brings_the_same_way_back()
    {
        Vector3D from = SurvivalWorld.Stations["Kemik Station"] + new Vector3D(0, 5000, 0), to = SurvivalWorld.Stations["Dustspire Junction"] + new Vector3D(0, -40_000, 5000);
        WayRound way = Find(from, to)!;
        Assert.NotEmpty(way.Bends);
        var note = new TripNote(0, 20, 100, 0, 0, 25, 20, 1, 0, 0, false, from, 25, 80, way.Distance / 1000, [], []) { Round = [.. way.Bends] };
        TripNote read = JsonSerializer.Deserialize<TripNote>(JsonSerializer.Serialize(note))!;
        WayRound again = WayRound.Along(read.Entrance, to, read.Round);
        for (double share = 0; share <= 1; share += 0.01)
            Assert.True((again.At(again.Distance * share) - way.At(way.Distance * share)).Length() < 1e-3);
        // One that goes straight says nothing of it, and one from before 0.9.2 reads as straight.
        string plain = JsonSerializer.Serialize(note with { Round = null });
        Assert.DoesNotContain("Round", plain);
        Assert.Null(JsonSerializer.Deserialize<TripNote>(plain)!.Round);
    }

    [Fact]
    public void Bends_that_make_no_sense_are_left_out()
    {
        var bad = new Bend(new Spot(0, 0, 0), new Spot(double.NaN, 0, 0), new Spot(1, 1, 1));
        WayRound way = WayRound.Along(default, new Vector3D(1000, 0, 0), [bad]);
        Assert.Equal(1000, way.Distance);
        Assert.Empty(way.Bends);
    }
}
