using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;
using Xunit.Abstractions;

namespace WormholeDrive.Tests;

public class TunnelFlightTests(ITestOutputHelper output)
{
    private static TunnelFlight Long(double halfWidth = 0) => new(new Flight(120, 60, 20, 0, 80, 80), 60, 60, 5, halfWidth);

    /// <summary>The shader's Steer, as it turns a line of sight (x across, y up, z ahead).</summary>
    private static Vector3D SteerRay(Vector3D r, double lean, double yaw, double pitch)
    {
        double a = -lean, x = r.X * Math.Cos(a) - r.Y * Math.Sin(a), y = r.X * Math.Sin(a) + r.Y * Math.Cos(a), z = r.Z;
        (x, z) = (x * Math.Cos(yaw) + z * Math.Sin(yaw), z * Math.Cos(yaw) - x * Math.Sin(yaw));
        (y, z) = (y * Math.Cos(pitch) + z * Math.Sin(pitch), z * Math.Cos(pitch) - y * Math.Sin(pitch));
        return new Vector3D(x, y, z);
    }

    private static Vector3D Local(Vector3D shader) => new(shader.X, shader.Y, -shader.Z);

    [Theory]
    [InlineData(0.3, 0, 0), InlineData(0, 0.2, 0), InlineData(0, 0, 0.15), InlineData(-0.35, 0.12, -0.08)]
    public void The_ship_turns_as_the_shader_turned_the_view(double lean, double yaw, double pitch)
    {
        Quaternion q = TunnelFlight.Turned(lean, yaw, pitch);
        var random = new Random(7);
        for (int i = 0; i < 20; i++)
        {
            var d = Vector3D.Normalize(new Vector3D(random.NextDouble() - 0.5, random.NextDouble() - 0.5, random.NextDouble() - 0.5));
            Vector3D want = Local(SteerRay(d, lean, yaw, pitch)), got = Vector3D.Transform(Local(d), q);
            Assert.True((want - got).Length() < 1e-5, $"{d}: {got} not {want}");
        }
    }

    [Fact]
    public void Let_out_in_a_bend_it_flies_on_where_its_nose_points()
    {
        TunnelFlight f = Long();
        var course = new Course(0, 0, 120, 60, 10, 1);
        Vector3D entered = Vector3D.Normalize(new Vector3D(1, 0.3, -2)), leaves = Vector3D.Normalize(new Vector3D(-1, 0.2, 0.4));
        Quaternion way = Flying.Frame(entered);
        double most = 0;
        for (double t = 0; t < 120; t += 0.5)
        {
            var flown = f.At(t);
            Quaternion nose = Flying.At(course, t, 0, way, new Pose(default, way), flown).Turn;
            Vector3D points = Vector3D.Transform(new Vector3D(0, 0, -1), nose), turned = Vector3D.Transform(new Vector3D(0, 0, -1), Flying.Out(entered, leaves, nose));
            Assert.True((Flying.LetOut(course, t, entered, entered, flown.Turn, false) - points).Length() < 1e-4, $"{t}: its exit leads straight on");
            Assert.True((Flying.LetOut(course, t, entered, leaves, flown.Turn, false) - turned).Length() < 1e-4, $"{t}: its exit leads another way");
            most = Math.Max(most, Math.Acos(Math.Min(1, Vector3D.Dot(points, entered))) * 180 / Math.PI);
        }
        Assert.True(most > 5, $"it never turned further than {most:0.0} degrees: this proves nothing");
    }

    [Fact]
    public void Let_out_where_ships_are_held_steady_it_flies_straight_on() =>
        Assert.True((Flying.LetOut(new Course(0, 0, 120, 60, 10, 1), 40, new Vector3D(0, 0, -3), new Vector3D(0, 0, -1), null, still: true) - new Vector3D(0, 0, -1)).Length() < 1e-6);

    [Fact]
    public void It_goes_in_and_comes_out_straight_and_in_the_middle()
    {
        TunnelFlight f = Long();
        foreach (double t in new[] { 0.0, 0.5, 119.8, 120 })
        {
            var (across, up, turn) = f.At(t);
            Assert.True(Math.Abs(across) < 0.5 && Math.Abs(up) < 0.5, $"{t}: off by {across:0.00}, {up:0.00}");
            Assert.True(Math.Abs(Quaternion.Dot(turn, Quaternion.Identity)) > 0.9999, $"{t}: turned {turn}");
        }
    }

    [Fact]
    public void In_the_middle_of_a_trip_it_flies_about_and_leans_no_more_than_some_24_degrees()
    {
        TunnelFlight f = Long();
        double furthest = 0, steepest = 0, roughest = 0, dt = 1 / 60.0;
        (double, double) Off(double t) { var p = f.At(t); return (p.Across, p.Up); }
        for (double t = 10; t < 110; t += dt)
        {
            var (across, up, turn) = f.At(t);
            furthest = Math.Max(furthest, Math.Sqrt(across * across + up * up));
            steepest = Math.Max(steepest, 2 * Math.Acos(Math.Min(1, Math.Abs(turn.W))) * 180 / Math.PI);
            var (a0, u0) = Off(t - dt); var (a2, u2) = Off(t + dt);
            roughest = Math.Max(roughest, Math.Sqrt(Math.Pow((a2 - 2 * across + a0) / (dt * dt), 2) + Math.Pow((u2 - 2 * up + u0) / (dt * dt), 2)));
        }
        output.WriteLine($"radius 60 m: strays up to {furthest:0.0} m, turns up to {steepest:0.0} deg, pushed at most {roughest:0.0} m/s2");
        Assert.InRange(furthest, 5, 0.9 * 60);
        Assert.InRange(steepest, 2, 30);
        Assert.True(roughest < 60, "pushed about harder than anyone aboard could stand");
    }

    [Fact]
    public void With_no_room_to_spare_it_keeps_to_the_middle()
    {
        TunnelFlight f = Long(halfWidth: 59);
        for (double t = 0; t < 120; t += 0.25)
        {
            var (across, up, _) = f.At(t);
            Assert.True(Math.Abs(across) < 1e-9 && Math.Abs(up) < 1e-9);
        }
        Assert.Equal(0, TunnelFlight.Room(60, 60));
        Assert.Equal(1, TunnelFlight.Room(60, 10));
    }

    [Fact]
    public void It_goes_aside_for_a_bridge_where_the_shader_draws_one()
    {
        // The first stretch always holds a bridge (TunnelRoute.WhatLies), at 1.5 stretches along.
        var (by, held) = TunnelFlight.Aside(1.5 * TunnelRoute.Stretch, 5, 1, 10, 0.1, 0.2);
        Assert.InRange(Math.Sqrt(by.X * by.X + by.Y * by.Y), 0.4, 0.5);
        Assert.Equal(1, held, 6);
        Assert.Equal((default, 0.0), TunnelFlight.Aside(1.5 * TunnelRoute.Stretch, 5, 1, 1, 0.1, 0.2));   // too wide, or too short a trip: none
    }

    /// <summary>How far a point is from the nearest bridge, as WormholeField.hlsli (Bridges) has it; x across, y up, z ahead of the ship, in radii.</summary>
    private static double ToBridge(double x, double y, double z, double path, double t, double bend, int route, int cells)
    {
        double along1 = z + path;
        int i = (int)Math.Floor(along1 / TunnelRoute.Stretch);
        Landmark what = i < cells ? TunnelRoute.WhatLies(i, route) : Landmark.Nothing;
        if (what is not (Landmark.Bridge or Landmark.Crossed))
            return 4;
        double tilt = (MouthCycle.KnotHash(route, i, 203) - 0.5) * 0.7, side = MouthCycle.KnotHash(route, i, 201) < 0.5 ? -1 : 1;
        double dz = along1 - (i + 0.5) * TunnelRoute.Stretch;
        bool second = what == Landmark.Crossed && dz > 2.1;
        if (second)
            (dz, tilt) = (dz - 4.2, tilt + 0.52);
        if (Math.Abs(dz) > 3.4)
            return Math.Abs(dz) - 2.2;
        Vec2 q = new Vec2(x, y) - TunnelFlight.Axis(z, t, bend);
        double along = q.X * Math.Cos(tilt) + q.Y * Math.Sin(tilt), up = -q.X * Math.Sin(tilt) + q.Y * Math.Cos(tilt), out1 = Math.Min(Math.Abs(along) / 1.39, 1.15);
        up += side * (0.32 - 0.20 * out1 * out1);
        dz += (second ? -0.40 : 0.45) * along;
        return (Math.Sqrt(up * up + dz * dz * 0.62 * 0.62) - (0.115 + 0.46 * Math.Pow(out1, 4))) * 0.80;
    }

    [Theory]
    [InlineData(50, 8, 12), InlineData(50, 15, 30), InlineData(50, 22, 45), InlineData(60, 10, 90), InlineData(25, 6, 10), InlineData(100, 40, 80)]
    public void No_part_of_the_ship_touches_a_bridge(double radius, double halfWidth, double halfLength)
    {
        double nearest = 9;
        string where = "";
        for (int route = 0; route < 16; route++)
        {
            var f = new TunnelFlight(new Flight(60, radius, halfLength + Doorway.Deep(radius), halfLength + Doorway.Deep(radius), 60, 60), radius, radius, route, halfWidth, halfLength);
            int cells = TunnelFlight.Stretches(60, radius, halfWidth);
            for (double t = 2; t < 58; t += 0.05)
            {
                var (across, up, turn) = f.At(t);
                double bend = f.Bend(t);
                for (int s = -4; s <= 4; s++)
                    for (int a = 0; a < 8; a++)
                    {
                        Vector3D p = Vector3D.Transform(new Vector3D(halfWidth * Math.Cos(a * Math.PI / 4), halfWidth * Math.Sin(a * Math.PI / 4), halfLength * s / 4.0), turn) + new Vector3D(across, up, 0);
                        double d = ToBridge(p.X / radius, p.Y / radius, -p.Z / radius, t * TunnelRoute.Speed, t, bend, route, cells);
                        if (d < nearest)
                            (nearest, where) = (d, $"route {route} at {t:0.00} s");
                    }
            }
        }
        output.WriteLine($"a ship {2 * halfWidth:0} m wide and {2 * halfLength:0} m long in a tunnel {2 * radius:0} m wide keeps {nearest * radius:0.0} m from every bridge ({where})");
        Assert.True(nearest > 0.02, $"it comes within {nearest * radius:0.0} m of a bridge, {where}");
    }

    [Fact]
    public void A_ship_as_wide_as_the_tunnel_meets_no_bridges()
    {
        Assert.True(TunnelFlight.TooWide(50, 30));
        Assert.Equal(1, TunnelFlight.Stretches(120, 50, 30));
        for (int route = 0; route < 16; route++)
            Assert.Equal(Landmark.Nothing, TunnelRoute.WhatLies(0, route));
    }

    [Fact]
    public void The_bends_meet_at_the_ship_and_settle_before_they_can_no_longer_be_told()
    {
        Assert.Equal(default, TunnelFlight.Axis(0, 37.2, 1));
        Assert.Equal(1, TunnelFlight.Lasting(100));
        Assert.Equal(0, TunnelFlight.Lasting(TunnelRoute.LongestPath));
        Assert.Equal(1, TunnelFlight.ShaderBend(200));
        Assert.Equal(0, TunnelFlight.ShaderBend(-10));
    }

    [Fact]
    public void Too_short_a_trip_isnt_flown() =>
        Assert.False(TunnelFlight.Flies(3));
}
