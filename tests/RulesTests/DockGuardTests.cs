using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>Docked ships in the tunnel: the push that drives them all doesn't set them drifting, and one that drifts all the same is found.</summary>
public class DockGuardTests
{
    private const double Tick = 1 / 60.0;

    private static (DockGuard Guard, int Told) Fly(double seconds, Func<double, double> off)
    {
        var guard = new DockGuard();
        int told = 0;
        for (double t = 0; t < seconds; t += Tick)
            if (guard.Look(off(t), 0))
                told++;
        return (guard, told);
    }

    [Fact]
    public void Ships_that_sit_where_they_sat_are_no_news() =>
        Assert.Equal(0, Fly(600, t => 0.03 * Math.Abs(Math.Sin(t * 40))).Told); // the tremble of the reckoning, ten minutes long

    [Fact]
    public void One_odd_step_is_not_a_drift() => Assert.Equal(0, Fly(60, t => (int)(t * 60) % 20 < 3 ? 2 : 0).Told);

    [Fact]
    public void A_ship_that_slipped_is_told_of_once_and_how_far()
    {
        (DockGuard guard, int told) = Fly(60, t => t < 5 ? 0 : 7.98);
        Assert.Equal(1, told);
        Assert.Equal(7.98, guard.Furthest);
    }

    [Fact]
    public void A_slow_drift_is_found_too() => Assert.Equal(1, Fly(600, t => t * 0.001).Told);

    [Fact]
    public void One_that_undocked_and_flew_off_does_not_count_as_drift()
    {
        (DockGuard guard, int told) = Fly(60, t => t < 5 ? 0 : 400);
        Assert.Equal(0, told);
        Assert.Equal(0, guard.Furthest);
    }

    [Fact]
    public void Numbers_that_are_none_do_nothing()
    {
        var guard = new DockGuard();
        for (int i = 0; i < 100; i++)
            Assert.False(guard.Look(double.NaN, double.PositiveInfinity));
    }

    // The game (MultiEntitySharedMotionSessionComponent.ApplyPendingVelocityChanges) moves ships docked to each other as one body. It adds
    // up what each one's own speed changed by, times its mass, and the turning that gives about the middle of them all.
    private static readonly (Vector3D At, double Mass)[] Ships = [(new(0, 0, 0), 4_000_000), (new(38, 6, -12), 900_000), (new(-21, -9, 30), 60_000)];

    private static (Vector3D Speed, Vector3D Twist) Push(Func<int, Vector3D> change)
    {
        double mass = Ships.Sum(s => s.Mass);
        Vector3D middle = Ships.Aggregate(Vector3D.Zero, (sum, s) => sum + s.At * s.Mass) / mass, push = Vector3D.Zero, twist = Vector3D.Zero;
        for (int i = 0; i < Ships.Length; i++)
        {
            push += change(i) * Ships[i].Mass;
            twist += Vector3D.Cross(Ships[i].At - middle, change(i) * Ships[i].Mass);
        }
        return (push / mass, twist / mass);
    }

    [Fact]
    public void Pushing_every_ship_alike_moves_them_all_as_fast_and_twists_nothing()
    {
        var speed = new Vector3D(3, -1, 55);
        (Vector3D gets, Vector3D twist) = Push(_ => speed);
        Assert.True((gets - speed).Length() < 1e-9);
        Assert.True(twist.Length() < 1e-9);
    }

    [Fact]
    public void Pushing_the_carrier_alone_would_have_been_too_slow_and_twisted_them()
    {
        (Vector3D gets, Vector3D twist) = Push(i => i == 0 ? new Vector3D(0, 0, 55) : Vector3D.Zero);
        Assert.True(gets.Z < 46);
        Assert.True(twist.Length() > 1);
    }

    [Fact]
    public void In_a_turn_each_gets_the_speed_of_its_own_spot_so_the_middle_goes_as_a_rigid_ship_would()
    {
        Vector3D speed = new(0, 0, 55), turning = new(0.02, 0.1, 0);
        double mass = Ships.Sum(s => s.Mass);
        Vector3D middle = Ships.Aggregate(Vector3D.Zero, (sum, s) => sum + s.At * s.Mass) / mass;
        (Vector3D gets, _) = Push(i => Footing.FloorSpeed(speed, turning, Ships[0].At, Ships[i].At));
        Assert.True((gets - Footing.FloorSpeed(speed, turning, Ships[0].At, middle)).Length() < 1e-9);
    }
}
