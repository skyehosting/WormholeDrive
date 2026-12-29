using System.Diagnostics;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class FlyOnTests
{
    private static Crossing Line(double gap = 40, double r = 30, double trip = 20)
    {
        var world = new Crossing(r, trip, false);
        for (int i = 0; i < 3; i++)
            world.Ships.Add(Cases.Ship("ABC"[i].ToString(), "fighter", 60, -240 - i * (15 + gap), 3 - 3 * i));
        return world;
    }

    /// <summary>The crossing as far as this moment, and the one player who looks.</summary>
    private static (Crossing World, Client Eyes) Until(double time, int who = 1, double gap = 40)
    {
        Crossing world = Line(gap);
        var scene = new Scene(world, Net.Here, 60, 5);
        Client eyes = scene.Watch(world.Ships[who]);
        scene.Run(longest: time);
        return (world, eyes);
    }

    private static Sighted See(Crossing world, Traveller s)
    {
        (Vector3D at, Vector3D speed) = world.Place(s);
        return new Sighted(at, speed, world.Now, s.Hull.HalfLength, s.Hull.Width / 2) { Turn = world.Turned(s) };
    }

    private static List<(Traveller, Sighted)> All(Crossing world, Traveller but) => world.Ships.Where(s => s != but).Select(s => (s, See(world, s))).ToList();

    [Fact]
    public void A_ship_ahead_flies_on_as_it_is_taken_in_and_is_where_it_is_drawn_long_before_the_far_end()
    {
        (Crossing world, Client eyes) = Until(8.5);
        Traveller a = world.Ships[0];
        Assert.Equal((Leg.Lane, Stretch.Lane), (eyes.Leg, a.Where));
        Assert.NotNull(eyes.Fly.Of(a));
        Assert.InRange(eyes.Of(a).At.Z, 50, 65);          // still 55 m ahead, as it was outside
        Assert.InRange(eyes.Of(a).Off, 20, 600);          // and truly somewhere else
        (world, eyes) = Until(17);
        Assert.Null(eyes.Fly.Of(world.Ships[0]));
        Assert.Null(eyes.Fly.Of(world.Ships[2]));
        Assert.False(eyes.Fly.Any);
    }

    [Fact]
    public void To_somebody_who_is_still_outside_a_ship_that_is_taken_in_is_gone_in_the_mist_as_ever()
    {
        // (C is 330 m behind A, and its boarding hasn't begun as A is taken in: A's picture is kept, and not shown.)
        Crossing world = Line(gap: 150);
        var scene = new Scene(world, Net.Here, 60, 5);
        Client eyes = scene.Watch(world.Ships[2]);
        bool kept = false;
        scene.Each = (c, _) =>
        {
            if (c.Leg == Leg.Before && !c.Seen!.EyesIn && !c.Seen.Aboard && world.Ships[0].Where == Stretch.Lane)
            {
                kept |= c.Fly.Ship(world.Ships[0])!.Carried;
                Assert.Null(c.Fly.Of(world.Ships[0]));
            }
        };
        scene.Run(longest: 20);
        Assert.True(kept);
    }

    [Fact]
    public void Whoever_turns_away_before_the_opening_only_looks_on_from_then()
    {
        // B follows close behind A, and has been told that it goes through as A is taken in.
        (Crossing world, Client eyes) = Until(6.3);
        Traveller a = world.Ships[0];
        Assert.Equal((Leg.Before, Stretch.Lane), (eyes.Leg, a.Where));
        Assert.NotNull(eyes.Fly.Of(a));
        eyes.Fly.Step(world.Now + 0.02, eyes.Me, eyes.Seen! with { Aboard = false, EyesIn = false }, All(world, eyes.Me));
        Assert.Null(eyes.Fly.Of(a));
        eyes.Fly.Step(world.Now + 0.04, eyes.Me, eyes.Seen! with { Aboard = true, EyesIn = false }, All(world, eyes.Me));
        Assert.Null(eyes.Fly.Of(a)); // (nor does it pop up again for them)
    }

    [Fact]
    public void All_that_belongs_to_a_ship_is_drawn_as_one()
    {
        (Crossing world, Client eyes) = Until(8.5);
        Picture picture = eyes.Fly.Of(world.Ships[0])!.Value;
        Vector3D at = world.Place(world.Ships[0]).At, wheel = at + new Vector3D(3, -2, 6), pilot = at + new Vector3D(0, 1, -4);
        Assert.Equal((wheel - pilot).Length(), (picture.For(wheel)!.Value.Of(wheel) - picture.For(pilot)!.Value.Of(pilot)).Length(), 4);
        // A wheel this game hears of a frame later stands where the ship was, and is drawn on the ship all the same.
        if (picture.Before is { } before)
            Assert.InRange((before.Of(before.From + new Vector3D(3, -2, 6)) - picture.Now.Of(picture.Now.From + new Vector3D(3, -2, 6))).Length(), 0, 1e-3);
    }

    [Fact]
    public void As_the_player_crosses_over_to_another_ship_nothing_moves_in_the_picture()
    {
        (Crossing world, Client eyes) = Until(9.5, who: 1);
        (Traveller a, Traveller b, Traveller c) = (world.Ships[0], world.Ships[1], world.Ships[2]);
        Vector3D was = eyes.Fly.Of(c)!.Value.Now.To;
        const double dt = 1 / 60.0;
        world.Tick(dt);
        eyes.Fly.Step(world.Now, a, eyes.Seen! with { Self = See(world, a) }, All(world, a));
        // C flies on by what it flew before, as measured against the lane; and the ship the player left is one of the others now.
        Assert.InRange((eyes.Fly.Of(c)!.Value.Now.To - was).Length(), 0, 220 * dt);
        Assert.NotNull(eyes.Fly.Ship(b));
        Assert.Null(eyes.Fly.Of(a));
    }

    [Fact]
    public void A_ship_that_is_gone_is_forgotten_and_so_are_all_when_the_trip_is_over()
    {
        (Crossing world, Client eyes) = Until(8.5);
        Traveller a = world.Ships[0];
        double now = world.Now;
        for (int i = 0; i < 40; i++)
        {
            world.Tick(1 / 60.0);
            eyes.Fly.Step(now += 1 / 60.0, eyes.Me, eyes.Seen! with { Self = See(world, eyes.Me) }, All(world, eyes.Me).Where(s => s.Item1 != a).ToList());
        }
        Assert.Null(eyes.Fly.Ship(a));
        Assert.Null(eyes.Fly.Of(a));
        eyes.Fly.Forget();
        Assert.False(eyes.Fly.Any);
        Assert.All(world.Ships, s => Assert.Null(eyes.Fly.Of(s)));
    }

    [Fact]
    public void A_ship_that_is_destroyed_just_as_it_is_taken_in_takes_nobody_else_with_it()
    {
        // (A server that keeps no far ships in a player's game takes them out of it as they are moved. This one was seen to keep them: so this one is simply gone.)
        Crossing world = Line(gap: 150);
        var scene = new Scene(world, Net.Here, 60, 5);
        Client eyes = scene.Watch(world.Ships[2]);
        bool dead = false, others = false;
        scene.Each = (c, now) =>
        {
            others |= dead && c.Fly.Ship(world.Ships[0])?.Carried == true;
            if (dead || world.Ships[1].Where != Stretch.Lane)
                return;
            dead = true;
            c.Fly.Gone(world.Ships[1]);
        };
        scene.Run(longest: 15);
        Assert.True(dead && others);
        Assert.DoesNotContain(eyes.Log, l => l.Contains("has left this player's game"));
    }

    [Fact]
    public void Left_early_or_thrown_out_and_everybody_is_where_they_are_at_once()
    {
        (Crossing world, Client eyes) = Until(8.5);
        Assert.True(eyes.Fly.Any);
        Sighted away = See(world, eyes.Me) with { At = new Vector3D(7e6, 7e6, 7e6) };
        eyes.Fly.Step(world.Now + 0.02, eyes.Me, eyes.Seen! with { Self = away }, All(world, eyes.Me));
        Assert.False(eyes.Fly.Any);
        Assert.All(world.Ships, s => Assert.Null(eyes.Fly.Of(s)));
    }

    [Fact]
    public void Without_a_word_of_the_trip_nothing_stays_away_from_where_it_is()
    {
        Crossing world = Line();
        var scene = new Scene(world, Net.NoNews, 60, 5);
        Client eyes = scene.Watch(world.Ships[1]);
        double since = double.NaN;
        scene.Each = (c, now) =>
        {
            if (c.Leg == Leg.Lane && double.IsNaN(since))
                since = now;
            if (now > since + 1.6)
                Assert.False(c.Fly.Any);
        };
        scene.Run();
        Assert.False(double.IsNaN(since));
    }

    [Fact]
    public void Forty_ships_cost_next_to_nothing()
    {
        var world = new Crossing(120, 40, true);
        for (int i = 0; i < 40; i++)
            world.Ships.Add(Cases.Ship("S" + i, "fighter", 60, -240 - i * 30, 30 * Math.Cos(i), 30 * Math.Sin(i)));
        var scene = new Scene(world, Net.Here, 60, 5);
        Client eyes = scene.Watch(world.Ships[20]);
        scene.Run(longest: 25);
        double now = world.Now;
        List<(Traveller, Sighted)> all = All(world, eyes.Me);
        for (int i = 0; i < 200; i++)
            eyes.Fly.Step(now += 1 / 60.0, eyes.Me, eyes.Seen!, all);
        var clock = Stopwatch.StartNew();
        const int frames = 2000;
        for (int i = 0; i < frames; i++)
            eyes.Fly.Step(now += 1e-4, eyes.Me, eyes.Seen!, all);
        double each = clock.Elapsed.TotalMilliseconds / frames;
        Assert.True(each < 1, $"{each:0.000} ms a frame for {all.Count} ships");
        Console.WriteLine($"{each:0.000} ms a frame for {all.Count} ships");
    }
}
