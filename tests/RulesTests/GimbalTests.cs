using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The ball of a station machine in its three rings: each ring stays on the axles of the one round it, and nothing jumps.</summary>
public class GimbalTests
{
    private const double Picture = 1 / 60.0;

    // As they are hung (tools/content/drives/gimbal.py).
    private static readonly Quaternion Outer = Turn(Vector3.UnitX, -58), Middle = Outer * Turn(Vector3.UnitZ, -90) * Turn(Vector3.UnitX, -38), Inner = Middle * Turn(Vector3.UnitZ, -90) * Turn(Vector3.UnitX, -52),
        Ball = Turn(Vector3.UnitX, -28);
    private static readonly Vector3 Heart = new(0.125f, 0.245f, 0.005f);
    private static readonly (GimbalPart Part, Quaternion Hung)[] All = [(GimbalPart.Outer, Outer), (GimbalPart.Middle, Middle), (GimbalPart.Inner, Inner), (GimbalPart.Cap, Ball), (GimbalPart.Cap, Ball * Turn(Vector3.UnitX, 180)), (GimbalPart.Ball, Ball)];

    private static Quaternion Turn(Vector3 round, double degrees) => Quaternion.CreateFromAxisAngle(round, (float)(degrees * Math.PI / 180));
    private static Gimbal New() => new(Outer, Middle, Inner, Ball);
    private static double Degrees(Quaternion a, Quaternion b) => 2 * Math.Acos(Math.Min(1, Math.Abs((double)a.X * b.X + (double)a.Y * b.Y + (double)a.Z * b.Z + (double)a.W * b.W))) * 180 / Math.PI;
    private static void Same(Vector3 a, Vector3 b) => Assert.True((a - b).Length() < 0.002f, $"{a} is not {b}");

    [Fact]
    public void It_begins_as_the_game_hangs_it()
    {
        Gimbal gimbal = New();
        gimbal.Move(Lamp.Active, 100);
        foreach ((GimbalPart part, Quaternion hung) in All)
        {
            (Vector3 at, Quaternion lies) = gimbal.Stand(part, Heart, hung);
            Same(Heart, at);
            Assert.True(Degrees(hung, lies) < 0.1, $"{part}");
        }
    }

    [Fact]
    public void Each_ring_turns_on_the_axles_of_the_one_round_it()
    {
        Gimbal gimbal = New();
        for (double now = 0; now < 40; now += Picture)
        {
            gimbal.Move(now < 20 ? Lamp.Active : Lamp.Ready, now);
            Quaternion outer = gimbal.Stand(GimbalPart.Outer, Heart, Outer).Lies, middle = gimbal.Stand(GimbalPart.Middle, Heart, Middle).Lies, inner = gimbal.Stand(GimbalPart.Inner, Heart, Inner).Lies;
            Same(Vector3.UnitX, outer * Vector3.UnitX);                       // on the frame, whose axles lie across
            Same(outer * -Vector3.UnitY, middle * Vector3.UnitX);             // on the outer one, square to its own axles
            Same(middle * -Vector3.UnitY, inner * Vector3.UnitX);
            Same(Ball * Vector3.UnitY, gimbal.Stand(GimbalPart.Ball, Heart, Ball).Lies * Vector3.UnitY);
        }
        Assert.True(Degrees(Outer, gimbal.Stand(GimbalPart.Outer, Heart, Outer).Lies) > 1); // (they did turn)
    }

    [Fact]
    public void The_caps_come_apart_along_the_spindle_while_it_works_and_shut_again()
    {
        Gimbal gimbal = New();
        Quaternion under = Ball * Turn(Vector3.UnitX, 180);
        double now = 0;
        void Run(Lamp lamp, double seconds) { for (double end = now + seconds; now < end; now += Picture) gimbal.Move(lamp, now); }
        Run(Lamp.Active, 5);
        Same(Heart + Ball * Vector3.UnitY * (float)Gimbal.Apart, gimbal.Stand(GimbalPart.Cap, Heart, Ball).At);
        Same(Heart - Ball * Vector3.UnitY * (float)Gimbal.Apart, gimbal.Stand(GimbalPart.Cap, Heart, under).At);
        Same(Heart, gimbal.Stand(GimbalPart.Ball, Heart, Ball).At);
        Run(Lamp.Ready, 5);
        Same(Heart, gimbal.Stand(GimbalPart.Cap, Heart, Ball).At);
    }

    [Fact]
    public void Nothing_jumps_whatever_happens()
    {
        Gimbal gimbal = New();
        var chance = new Random(5);
        double now = 0, most = Gimbal.Working * (1 + 1.31 + 1.73) * 1.01;
        var was = All.Select(p => p.Hung).ToArray();
        Lamp lamp = Lamp.Ready;
        for (int i = 0; i < 6000; i++)
        {
            double step = chance.NextDouble() < 0.02 ? 0.2 : Picture;
            now += step;
            if (chance.NextDouble() < 0.01)
                lamp = (Lamp)chance.Next(4);
            gimbal.Move(lamp, now);
            for (int k = 0; k < All.Length; k++)
            {
                Quaternion lies = gimbal.Stand(All[k].Part, Heart, All[k].Hung).Lies;
                Assert.True(Degrees(was[k], lies) <= most * step + 0.2, $"{All[k].Part} turned {Degrees(was[k], lies):0.0} degrees in {step:0.000} s");
                was[k] = lies;
            }
        }
    }

    [Fact]
    public void Without_power_it_runs_out_and_a_long_stop_does_not_throw_it_round()
    {
        Gimbal gimbal = New();
        double now = 0;
        for (; now < 10; now += Picture)
            gimbal.Move(Lamp.Active, now);
        Quaternion before = gimbal.Stand(GimbalPart.Outer, Heart, Outer).Lies;
        now += 600;                                                          // the game stood still, or the player was far away
        gimbal.Move(Lamp.Active, now);
        Assert.True(Degrees(before, gimbal.Stand(GimbalPart.Outer, Heart, Outer).Lies) < 30);
        double off = now;
        for (; !gimbal.Still; now += Picture)
        {
            gimbal.Move(Lamp.Off, now);
            Assert.True(now - off < 10);
        }
        Assert.True(now - off > 3);                                          // it runs out, it isn't cut off
    }
}
