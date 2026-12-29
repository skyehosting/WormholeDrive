using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>What one player saw of one ship in one case, boiled down.</summary>
sealed record Result(string Group, string Case, Net Net, double Fps, Judge Judge, Scene Scene)
{
    public string Who => $"{Judge.Client.Me.Name} sees {Judge.Other.Name}";
}

/// <summary>
/// Every situation in which ships go through a wormhole near each other, and some more. A: a follower behind a ship; B: the ship looking back; C: the exit; D: lines, own
/// lanes, late ones, closing rings, broken trips, people outside, changing ships; E: sway, escorts, delay; F: an old server.
/// </summary>
static class Cases
{
    private static readonly (double R, string Short, string Long)[] Openings = [(10, "tiny", "narrow"), (15, "fighter", "narrow"), (30, "fighter", "hauler"), (50, "fighter", "freighter"), (120, "fighter", "carrier")];
    private static readonly double[] Gaps = [10, 40, 100, 200, 350], Speeds = [20, 50, 100, 300];
    private static readonly (double Trip, bool Gate)[] Trips = [(20, false), (6, false), (6, true), (40, true)];

    public static Traveller Ship(string name, string hull, double speed, double nose, double x = 0, double y = 0) => new(name, Hulls.Get(hull), speed, nose, new Vector3D(x, y, 0));

    /// <summary>One behind another, near enough to see each other, both looking.</summary>
    public static IEnumerable<(string Name, Func<Crossing> World)> Follow(Server kind = Server.Today, bool all = true)
    {
        foreach ((double r, string small, string big) in Openings)
            foreach ((string first, string second) in new[] { (small, small), (big, big), (small, big), (big, small) })
                foreach (double v in Speeds)
                    foreach (double gap in Gaps)
                        foreach ((double trip, bool gate) in Trips)
                            if (all || v is 50 or 100 && gap is 40 or 200)
                                yield return ($"r {r}, {first} then {second}, {v} m/s, {gap} m apart, {(gate ? "gate" : "ship")} {trip} s", () =>
                                {
                                    var world = new Crossing(r, trip, gate, kind, turnedBy: gate ? 70 : 0);
                                    Hull a = Hulls.Get(first), b = Hulls.Get(second);
                                    double off = Math.Max(0, Math.Min(0.3 * r, 0.85 * r - Math.Max(a.Width, b.Width) / 2));
                                    world.Ships.AddRange([Ship("A", first, v, -4 * v - 30, off, 0.3 * off), Ship("B", second, v, -4 * v - 30 - 2 * a.HalfLength - gap, -0.5 * off, -0.4 * off)]);
                                    return world;
                                });
    }

    /// <summary>Lines of three to five, of all sizes and distances.</summary>
    public static IEnumerable<(string Name, Func<Crossing> World)> Lines(Server kind = Server.Today)
    {
        foreach ((double r, string[] hulls) in new[] { (30.0, new[] { "fighter", "fighter", "fighter" }), (30, ["hauler", "fighter", "fighter"]), (30, ["fighter", "hauler", "fighter", "hauler"]), (50, ["fighter", "freighter", "fighter"]), (120, ["carrier", "fighter", "freighter", "fighter", "hauler"]), (10, ["tiny", "tiny", "tiny", "narrow"]) })
            foreach (double v in Speeds)
                foreach (double gap in new[] { 15.0, 40, 100, 200 })
                    foreach ((double trip, bool gate) in Trips)
                        yield return ($"r {r}, {string.Join(", ", hulls)}, {v} m/s, {gap} m apart, {(gate ? "gate" : "ship")} {trip} s", () =>
                        {
                            var world = new Crossing(r, trip, gate, kind, turnedBy: gate ? 110 : 0);
                            double nose = -4 * v - 30;
                            for (int i = 0; i < hulls.Length; i++)
                            {
                                Traveller s = Ship("ABCDE"[i].ToString(), hulls[i], v, nose, r > 20 ? 4 * Math.Sin(i * 2.1) : 0, r > 20 ? 3 * Math.Cos(i * 1.7) : 0);
                                world.Ships.Add(s);
                                nose -= 2 * s.Hull.HalfLength + gap;
                            }
                            return world;
                        });
    }

    /// <summary>
    /// Lines with seconds between the ships, so that a server may have let the first out while the last is on its way in; and each flies on behind the exit, or turns aside
    /// and stops there after 5 s, as people do.
    /// </summary>
    public static IEnumerable<(string Name, Func<Crossing> World)> Spaced()
    {
        foreach (int count in new[] { 3, 4, 5 })
            foreach ((double trip, bool gate) in new[] { (6.0, false), (12, true), (20, false), (20, true), (40, true) })
                foreach (double v in new[] { 55.0, 100, 150 })
                    foreach (double apart in new[] { 1.0, 2, 3, 4, 5, 7 })
                        foreach (bool stops in new[] { false, true })
                            yield return ($"{count} ships {apart} s apart, {v} m/s, {(gate ? "gate" : "ship")} {trip} s, {(stops ? "each stops behind the exit" : "all fly on")}", () =>
                            {
                                var world = new Crossing(30, trip, gate, turnedBy: gate ? 80 : 0);
                                for (int i = 0; i < count; i++)
                                {
                                    double side = 30 * (i + 1) * (i % 2 == 0 ? 1 : -1);
                                    Traveller s = Ship("ABCDE"[i].ToString(), "fighter", v, -240 - i * v * apart);
                                    if (stops)
                                        s.Pilot = (me, t) => Stops(world, me, t, side);
                                    world.Ships.Add(s);
                                }
                                return world;
                            });
    }

    private static Traveller Held(string name, string size, double speed, double nose, double late) => new(name, Hulls.Get(size), speed, nose) { HeldFor = late };

    /// <summary>What most do once they are out: aside, and to a stand.</summary>
    private static (double, Vector3D) Stops(Crossing world, Traveller me, double t, double side)
    {
        t -= Math.Max(0, (world.DeepOut + 2 * me.Hull.HalfLength) / me.ExitSpeed - 1); // (not before all of it is out of the ring)
        if (t > 5)
            me.AsideSpeed = default;
        if (t > 5 && me.Speed < 0.4)
            me.Speed = 0;
        return (t > 5 && me.Speed > 0 ? -20 : 0, new Vector3D(t is > 1 and <= 3 ? side / 4 : t is > 3 and <= 5 ? -side / 4 : 0, 0, 0));
    }

    /// <summary>All the rest, one by one.</summary>
    public static IEnumerable<(string Name, Func<Crossing> World)> Odd()
    {
        foreach (double v in new[] { 50.0, 100 })
        {
            yield return ($"side by side in a gate, {v} m/s", () => World(120, 20, true, Server.Today, Ship("A", "fighter", v, -4 * v, 30, 5), Ship("B", "fighter", v, -4 * v - 4, -30, 0)));
            yield return ($"side by side, close, {v} m/s", () => World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v, 8, 0), Ship("B", "fighter", v, -4 * v - 3, -8, 0)));
            yield return ($"a big one beside a small one, {v} m/s", () => World(120, 20, true, Server.Today, Ship("A", "freighter", v, -4 * v, 40, 0), Ship("B", "fighter", v, -4 * v - 50, -10, 0)));
            yield return ($"somebody on a jetpack beside a ship, {v} m/s", () => World(30, 20, false, Server.Today, Ship("A", "hauler", v, -4 * v, 0, 0), Ship("B", "person", v, -4 * v - 40, 17, 4)));
            yield return ($"somebody on a jetpack behind a ship, {v} m/s", () => World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v, 0, 0), Ship("B", "person", v, -4 * v - 25, 2, 1)));
            yield return ($"a faster one behind, {v} then {v + 40} m/s", () => World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v, 2, 0), Ship("B", "fighter", v + 40, -4 * v - 15 - 150 - 4 * 40, -2, 0)));
            yield return ($"a slower one behind, {v} then {0.6 * v} m/s", () => World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v, 2, 0), Ship("B", "fighter", 0.6 * v, -2.4 * v - 15, -2, 0)));
            yield return ($"a late one, 6 s behind, {v} m/s", () => World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", v, -10 * v)));
            yield return ($"a late one as the first runs ahead, {v} m/s", () => World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", v, -21.5 * v)));
            yield return ($"lanes of their own, {v} m/s", () => World(30, 20, false, Server.Alone, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", v, -4 * v - 55)));
            yield return ($"swaying ships, {v} m/s", () => World(30, 20, false, Server.Sways, Ship("A", "fighter", v, -4 * v, 6, 2), Ship("B", "fighter", v, -4 * v - 55, -6, 0), Ship("C", "hauler", v, -4 * v - 120, 0, -5)));
            yield return ($"swaying ships in a small opening, {v} m/s", () => World(10, 20, false, Server.Sways, Ship("A", "tiny", v, -4 * v, 2, 0), Ship("B", "tiny", v, -4 * v - 35, -2, 0)));
            yield return ($"put out in front of the exit, {v} m/s", () => World(30, 20, true, Server.InFront, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", v, -4 * v - 55), Ship("C", "hauler", v, -4 * v - 130)));
            yield return ($"the first is thrown out of the tunnel, {v} m/s", () =>
            {
                Crossing w = World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", v, -4 * v - 55), Ship("C", "fighter", v, -4 * v - 110));
                w.ThrownOut[w.Ships[0]] = 14;
                return w;
            });
            yield return ($"the ship in the middle leaves the tunnel early, {v} m/s", () =>
            {
                Crossing w = World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", v, -4 * v - 55), Ship("C", "fighter", v, -4 * v - 110));
                w.ThrownOut[w.Ships[1]] = 9.5;
                return w;
            });
            yield return ($"the gate at the far end is in use for 5 s more, {v} m/s", () =>
            {
                Crossing w = World(30, 20, true, Server.Today, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", v, -4 * v - 55));
                w.BlockedUntil = 4 + 1.5 + 20 + 5;
                return w;
            });
            yield return ($"the one behind turns away before the opening, {v} m/s", () =>
            {
                Crossing w = World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", v, -4 * v - 200));
                w.Ships[1].Pilot = (s, out1) => w.Ships[0].Where != Stretch.Entrance && s.Where == Stretch.Entrance ? (-25, new Vector3D(15, 0, 0)) : (0, default);
                w.Ships[1].StopsAt = 60;
                return w;
            });
            yield return ($"one comes in at a slant, one stops just before the opening, {v} m/s", () =>
            {
                Crossing w = World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", v, -4 * v - 60, -40, 0), Ship("C", "fighter", v, -4 * v - 100, 14, 0));
                w.Ships[1].AsideSpeed = new Vector3D(40 * v / (4 * v + 60), 0, 0);
                w.Ships[1].Pilot = (s, out1) => (0, s.Where == Stretch.Entrance && s.Z > -20 ? -4 * s.AsideSpeed : default);
                w.Ships[2].StopsAt = 12;
                return w;
            });
            yield return ($"one stands beside the opening, one before it, {v} m/s", () =>
            {
                Crossing w = World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", 0, -120, 45, 0), Ship("C", "fighter", 0, -260, 0, 40));
                w.Ships[1].StopsAt = w.Ships[2].StopsAt = 0;
                return w;
            });
            foreach ((string how, double tunnel) in new[] { ("the dark, a tunnel of 15 m/s", 15.0), ("a tunnel of 40 m/s", 40), ("a tunnel of 300 m/s", 300) })
                yield return ($"{how}, {v} m/s", () => World(30, 20, false, Server.Today, tunnel, Ship("A", "fighter", v, -4 * v, 3, 0), Ship("B", "fighter", v, -4 * v - 55, -3, 0), Ship("C", "hauler", v, -4 * v - 130)));
            foreach (double slant in new[] { 4.0, 10 })
                yield return ($"they fly in {slant} degrees across, each to another side, {v} m/s", () =>
                {
                    // (Each through the middle halfway between the opening and where it is taken in.)
                    double aside = v * Math.Tan(slant * Math.PI / 180), middle = 0.5 * Doorway.Deep(30);
                    double From(double nose) => -aside * (middle - nose) / v;
                    Crossing w = World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v, From(-4 * v), 0), Ship("B", "fighter", v, -4 * v - 55, -From(-4 * v - 55), 3), Ship("C", "fighter", v, -4 * v - 110, 0, From(-4 * v - 110)));
                    (w.Ships[0].AsideSpeed, w.Ships[1].AsideSpeed, w.Ships[2].AsideSpeed) = (new Vector3D(aside, 0, 0), new Vector3D(-aside, 0, 0), new Vector3D(0, aside, 0));
                    return w;
                });
            foreach ((double r, double out1) in new[] { (50.0, 20.0), (20, 120), (120, 30) })
                yield return ($"from a gate of {r} m to one of {out1} m, {v} m/s", () =>
                {
                    var w = new Crossing(r, 12, true, Server.Today, turnedBy: 95, exitRadius: out1);
                    w.Ships.AddRange([Ship("A", "fighter", v, -4 * v, 0.2 * r, 0), Ship("B", "narrow", v, -4 * v - 55, -0.2 * r, 0), Ship("C", "fighter", v, -4 * v - 55 - 90 - 60, 0, 0.2 * r)]);
                    return w;
                });
            yield return ($"ships of other wormholes all about, {v} m/s", () => Among(World(30, 20, true, Server.Today, Ship("A", "fighter", v, -4 * v, 3, 0), Ship("B", "fighter", v, -4 * v - 55, -3, 0), Ship("C", "hauler", v, -4 * v - 130)), v));
            yield return ($"the ring shuts behind the second, {v} m/s", () =>
            {
                Crossing w = World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v), Ship("B", "hauler", v, -4 * v - 55), Ship("C", "fighter", v, -4 * v - 55 - 90 - 120));
                w.ShutAt = 4 + (55 + 45 + 20) / v; // (B's middle is 20 m past it)
                return w;
            });
            yield return ($"the first turns and brakes right after the exit, {v} m/s", () =>
            {
                Crossing w = World(30, 20, false, Server.Today, Ship("A", "fighter", v, -4 * v), Ship("B", "fighter", v, -4 * v - 55));
                w.Ships[0].Pilot = (s, out1) => out1 is > 1.5 and < 4 ? (-10, new Vector3D(18, 5, 0)) : (0, default);
                return w;
            });
        }
        foreach (double v in new[] { 55.0, 100 })
            yield return ($"the first stops behind the exit, the others fly out past it, {v} m/s", () =>
            {
                Crossing w = World(30, 20, true, Server.Today, Ship("A", "fighter", v, -240), Ship("B", "fighter", v, -240 - 5 * v), Ship("C", "fighter", v, -240 - 10 * v), Ship("D", "fighter", v, -240 - 15 * v));
                w.Ships[0].Pilot = (me, t) => Stops(w, me, t, 40);
                return w;
            });
        foreach ((double v, double apart, string size) in new[] { (100.0, 60.0, "fighter"), (300, 20, "tiny"), (300, 60, "hauler"), (50, 40, "narrow") })
            foreach (double trip in new[] { 8.0, 20 })
                yield return ($"the first is let out after the second, {size}, {v} m/s, {trip} s", () => World(30, trip, trip > 10, Server.Today, Held("A", size, v, -4 * v, 3.1), Ship("B", size, v, -4 * v - apart), Ship("C", "fighter", v, -4 * v - apart - 2 * v)));
        foreach (double joins in new[] { 5.2, 9, 14, 21.5, 24.9 })
            yield return ($"a player who comes into the game {joins} s after all began", () =>
            {
                Crossing w = World(30, 20, false, Server.Today, Ship("A", "fighter", 100, -400), Ship("B", "fighter", 100, -455), Ship("C", "hauler", 100, -560));
                w.JoinsAt = joins;
                return w;
            });
        // A big ship in the middle, with others below it, beside it and behind it: each comes out where it went in.
        foreach ((string to, double out1, bool gate) in new[] { ("a ship's exit", 120.0, false), ("a gate", 120, true), ("a smaller gate", 80, true) })
            foreach (double v in new[] { 55.0, 120 })
                yield return ($"with a big ship, to {to}, {v} m/s", () =>
                {
                    var w = new Crossing(120, 20, gate, turnedBy: gate ? 95 : 0, exitRadius: out1);
                    w.Ships.AddRange([Ship("A", "carrier", v, -4 * v), Ship("B", "fighter", v, -4 * v - 200, 0, -72), Ship("C", "fighter", v, -4 * v - 260, 80, 10), Ship("D", "hauler", v, -4 * v - 600 - 60, -20, 0)]);
                    return w;
                });
        // The escorts of the drive's panel (Escorts.cs): the leader beside the player with its stern at the player's bow, the follower 40 m behind; both go in at 55 m/s, and fly straight on for 8 s behind the exit.
        yield return ("escorts, a ship's wormhole", () => World(30, 20, false, Server.Today, Ship("A", "fighter", 55, -200, 3, 0), Ship("B", "fighter", 55, -200 - 15 - 15), Ship("C", "fighter", 55, -200 - 30 - 15 - 40, -2, 1)));
        yield return ("escorts, a gate of 6 s", () => World(50, 6, true, Server.Today, Ship("A", "fighter", 55, -200, 3, 0), Ship("B", "hauler", 55, -200 - 15 - 15), Ship("C", "fighter", 55, -200 - 30 - 90 - 40, -2, 1)));
    }

    private static Crossing World(double r, double trip, bool gate, Server kind, params Traveller[] ships) => World(r, trip, gate, kind, 100, ships);

    private static Crossing World(double r, double trip, bool gate, Server kind, double cruise, params Traveller[] ships)
    {
        var world = new Crossing(r, trip, gate, kind, cruise, gate ? 95 : 0);
        world.Ships.AddRange(ships);
        return world;
    }

    /// <summary>
    /// And others all about, none of whom go this way: one that flies into another opening beside this one, level with the first; one that comes through this one
    /// from its other side just before; one that is in another lane all along, and is let out of the same far gate; and a long line of another wormhole's.
    /// </summary>
    private static Crossing Among(Crossing world, double v)
    {
        double deep = world.Deep + 7.5;
        Way way = world.Entrance, out1 = world.Exit;
        Vector3D Lane(int lane, double at) => TransitLanes.PositionOf(lane) + way.Axis * at;
        Traveller Stranger(string name, Func<double, (Vector3D At, Vector3D Speed)> where) => new(name, Hulls.Get("fighter"), v, 0) { Where = Stretch.Away, Stranger = where };
        double beside = (4 * v + deep + 7.5) / v;
        world.Ships.Add(Stranger("beside", t => t < beside ? (way.Place(-4 * v - 7.5 + v * t, new Vector3D(92, 0, 0)), way.Axis * v) : t < beside + 25 ? (Lane(60, 100 * (t - beside)), way.Axis * 100) : (out1.Place(3_000 + v * (t - beside - 25), new Vector3D(500, 0, 0)), out1.Axis * v)));
        world.Ships.Add(Stranger("against", t => t < 3 ? (way.Place(-deep + v * (3 - t), new Vector3D(-4, 0, 0)), way.Axis * -v) : (TransitLanes.PositionOf(61) - way.Axis * (100 * (t - 3)), way.Axis * -100)));
        world.Ships.Add(Stranger("other way in", t => t < 21 ? (Lane(62, 100 * t), way.Axis * 100) : (out1.Place(-deep + v * (t - 21), default), out1.Axis * v)));
        for (int i = 0; i < 5; i++)
        {
            int n = i;
            world.Ships.Add(Stranger("line " + i, t => (Lane(63, 2000 + 100 * t - 60 * n), way.Axis * 100)));
        }
        return world;
    }

    /// <summary>Runs a case with everybody in it looking at everybody else.</summary>
    public static IEnumerable<Result> Run(string group, string name, Func<Crossing> make, Net net, double fps, bool fly = true, bool sky = true, bool behind = false, bool masked = false, int seed = 5)
    {
        Crossing world = make();
        var scene = new Scene(world, net, fps, seed);
        foreach (Traveller s in world.Ships.Where(s => s.StopsAt == null && s.Stranger == null))
            scene.Watch(s, behind, fly, sky, masked);
        scene.Run(after: group is "spaced" or "line" ? 15 : group == "odd" ? 25 : 6);
        return scene.Judges.Select(j => new Result(group, name, net, fps, j, scene));
    }
}
