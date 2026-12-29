using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What presses in the ball of a station machine as ships go through its gate, and the plates that hold against it.</summary>
public class CorePressureTests
{
    private const double Picture = 1 / 60.0;

    /// <summary>The middle of the Vessel's ball on its block (CoreTable), how far out its plates lie, and how high on it a rod holds one, in degrees (tools/content/drives/vessel.py).</summary>
    private static readonly Vector3 Heart = CoreTable.Cores[DriveSize.StationVessel].Heart;
    private const double Armour = 1.58, HeldAt = 9, Lift = 0.43;

    /// <summary>The plates as the content hangs them: where from the middle of the block's design, and how (x, y, z, w).</summary>
    private static readonly (string Name, Vector3 FromHeart, Quaternion Lies)[] Plates =
    [
        Plate("Vesper", -1.04302f, 0.53622f, -1.14302f, -0.376275f, -0.069739f, 0.908409f, 0.168364f), Plate("Halberd", -1.47506f, 0.53622f, -0.1f, 0, 0, 0.983255f, 0.182236f),
        Plate("Karrow", 1.04302f, 0.53622f, 0.94302f, 0.908409f, 0.168364f, 0.376275f, 0.069739f), Plate("Seven", 1.04302f, 0.53622f, -1.14302f, 0.908409f, 0.168364f, -0.376275f, -0.069739f),
        Plate("Tony", -1.04302f, -0.59622f, -1.14302f, -0.168364f, 0.908409f, -0.069739f, 0.376275f), Plate("Runs", -1.04302f, -0.59622f, 0.94302f, -0.168364f, 0.908409f, 0.069739f, -0.376275f),
        Plate("Fused", 1.04302f, -0.59622f, 0.94302f, 0.069739f, -0.376275f, -0.168364f, 0.908409f), Plate("Pulls", 1.04302f, -0.59622f, -1.14302f, -0.069739f, 0.376275f, -0.168364f, 0.908409f),
        Plate("Pearl", -1.04302f, 0.53622f, 0.94302f, 0.376275f, 0.069739f, 0.908409f, 0.168364f), Plate("White", 1.47506f, 0.53622f, -0.1f, 0.983255f, 0.182236f, 0, 0),
        Plate("Grey", 0, 0.53622f, 1.37506f, 0.695266f, 0.12886f, 0.695266f, 0.12886f), Plate("Grey", 0, -0.59622f, 1.37506f, -0.12886f, 0.695266f, 0.12886f, -0.695266f),
        Plate("Grey", 1.47506f, -0.59622f, -0.1f, 0, 0, -0.182236f, 0.983255f), Plate("Orange", -1.47506f, -0.59622f, -0.1f, -0.182236f, 0.983255f, 0, 0),
    ];

    private static (string, Vector3, Quaternion) Plate(string name, float x, float y, float z, float i, float j, float k, float w) => (name, new Vector3(x, y + 0.03f, z + 0.1f), Quaternion.Normalize(new Quaternion(i, j, k, w)));

    private static CorePressure Settled(Lamp lamp, bool passing, double seconds)
    {
        var pressure = new CorePressure();
        for (double now = 0; now < seconds; now += Picture)
            pressure.Move(lamp, passing, now);
        return pressure;
    }

    [Fact]
    public void Nothing_presses_without_a_gate_and_a_little_does_with_one()
    {
        Assert.Equal(0, Settled(Lamp.Off, false, 20).Now, 3);
        Assert.Equal(0, Settled(Lamp.Ready, true, 20).Now, 3);
        Assert.InRange(Settled(Lamp.Active, false, 20).Now, 0.05, 0.30);
        Assert.InRange(Settled(Lamp.Active, true, 20).Now, 0.8, 1.2);
    }

    [Fact]
    public void A_ship_swells_it_and_it_swings_back_until_it_has_settled()
    {
        var pressure = new CorePressure();
        var during = new List<double>();
        var after = new List<double>();
        double was = double.NaN;
        for (double now = 0; now < 40; now += Picture)
        {
            pressure.Move(Lamp.Active, now is > 10 and < 16, now);
            Assert.InRange(pressure.Now, 0, CorePressure.Most);
            if (!double.IsNaN(was))
                Assert.True(Math.Abs(pressure.Now - was) < 0.08, $"jumps at {now}"); // (never within one picture)
            was = pressure.Now;
            (now < 10 ? [] : now < 16 ? during : after).Add(pressure.Now);
        }
        Assert.True(during.Max() > 1.1, "it goes over before it settles");
        Assert.True(during.FindIndex(p => p > 0.8) * Picture is > 0.3 and < 1.5, "it takes about a second to come on");
        Assert.True(after.Min() < 0.05 && after.TakeLast(600).Max() < 0.30, "it swings under and is calm again");
    }

    [Fact]
    public void Slow_pictures_and_long_pauses_do_not_throw_it()
    {
        var pressure = new CorePressure();
        for (double now = 0; now < 30; now += 0.24)
        {
            pressure.Move(Lamp.Active, now > 8, now);
            Assert.InRange(pressure.Now, 0, CorePressure.Most);
        }
        pressure.Move(Lamp.Active, false, 500);
        Assert.InRange(pressure.Now, 0, 0.30);
        pressure.Move(Lamp.Active, true, 100); // (the clock can go back: another world)
        Assert.InRange(pressure.Now, 0.8, 1.2);
    }

    [Fact]
    public void The_ball_heaves_with_it_and_only_with_a_gate_open()
    {
        foreach (Lamp lamp in new[] { Lamp.Off, Lamp.Ready, Lamp.Recharging, Lamp.Active })
        {
            var power = new CorePower();
            power.Move(lamp, 0);
            Assert.Equal(power.Now, power.Shown(1), 9);
            Assert.Equal(lamp == Lamp.Active ? 1 - CorePower.Spares : power.Now, power.Shown(0), 9);
        }
    }

    [Fact]
    public void The_nearest_machine_holds_a_gate()
    {
        var gate = new Vector3D(1_000_000, 0, 50);
        Assert.Null(CorePressure.Behind(gate, []));
        Assert.Null(CorePressure.Behind(gate, [new Vector3D(1_000_000, 0, 50 + CorePressure.Farthest + 1)]));
        Assert.Equal(1, CorePressure.Behind(gate, [new Vector3D(1_000_400, 0, 0), new Vector3D(1_000_030, 0, 0), new Vector3D(0, 0, 0)]));
    }

    /// <summary>The rod of a plate is held by a sleeve that stands still: the plate can go nowhere but along it, and round it.</summary>
    [Fact]
    public void A_plate_stays_on_its_rod()
    {
        foreach ((string name, Vector3 from, Quaternion lies) in Plates)
        {
            Vector3 outwards = lies * Vector3.UnitX;
            double round = Math.Atan2(from.X, -from.Z), high = HeldAt * Math.PI / 180 * Math.Sign(from.Y);
            bool clamped = (int)Math.Round(round / (Math.PI / 4)) % 2 != 0;
            Vector3 rod = clamped ? (float)Armour * new Vector3((float)(Math.Sin(round) * Math.Cos(high)), (float)Math.Sin(high), (float)(-Math.Cos(round) * Math.Cos(high))) : from; // (the others are pushed by a telescope in their middle)
            Vector3 onPlate = Quaternion.Inverse(lies) * (rod - from);
            foreach ((Vector3 at, Quaternion turned) in Passing(from, lies))
            {
                Vector3 off = at + turned * onPlate - rod;
                Assert.True((off - outwards * Vector3.Dot(off, outwards)).Length() < 0.012f, $"{name}: its rod is {off} off");
                Assert.InRange(Vector3.Dot(turned * Vector3.UnitX, outwards), 0.9999f, 1.0001f);
            }
        }
    }

    /// <summary>No further than was tried on the model (nothing touched with every plate at 0.74 of its lift and 7 degrees, or 8 cm beyond it), and far enough to be seen.</summary>
    [Fact]
    public void Plates_are_pushed_out_then_drawn_in_and_turned()
    {
        var far = new List<double>();
        foreach ((string name, Vector3 from, Quaternion lies) in Plates)
        {
            Vector3 outwards = lies * Vector3.UnitX;
            List<(double Out, double Degrees)> way = Passing(from, lies).Select(p => ((double)Vector3.Dot(p.At - from, outwards) / Lift, Angle(lies, p.Turned))).ToList();
            Assert.InRange(way.Min(w => w.Out), 0.73, 0.85);
            Assert.InRange(way.Max(w => w.Out), 1.003, 1.17);
            far.Add(way.Max(w => w.Out));
            Assert.InRange(way.Max(w => w.Degrees), 4, 7.05);
            Assert.True(way.FindIndex(w => w.Out > 1.002) < way.FindIndex(w => w.Out < 0.85), $"{name}: pushed first");
            for (int i = 1; i < way.Count; i++)
                Assert.True(Math.Abs(way[i].Out - way[i - 1].Out) < 0.02 && Math.Abs(way[i].Degrees - way[i - 1].Degrees) < 0.25, $"{name} jumps");
        }
        Assert.True(far.Max() > 1.05, "where the pressure comes on first a plate is seen to give");
    }

    [Fact]
    public void Neighbours_turn_against_each_other()
    {
        foreach ((string name, Vector3 from, Quaternion lies) in Plates)
            foreach ((string other, Vector3 at, Quaternion hangs) in Plates.Where(p => (p.FromHeart - from).Length() is > 0.1f and < 1.2f))
                Assert.True(Way(from, lies) * Way(at, hangs) < 0, $"{name} and {other} turn the same way");

        static double Way(Vector3 from, Quaternion lies)
        {
            Quaternion turned = Passing(from, lies).MaxBy(p => Angle(lies, p.Turned)).Turned;
            return Vector3.Dot(Vector3.Cross(lies * Vector3.UnitY, turned * Vector3.UnitY), lies * Vector3.UnitX);
        }
    }

    [Fact]
    public void A_motor_corrects_in_steps_and_rests_in_between()
    {
        var pressure = new CorePressure();
        var hold = new PlateHold(Plates[0].FromHeart, Plates[0].Lies);
        int starts = 0, runs = 0, pictures = 0;
        for (double now = 0; now < 60; now += Picture, pictures++)
        {
            pressure.Move(Lamp.Active, false, now);
            bool ran = hold.Corrects;
            hold.Move(pressure.Now, now);
            starts += hold.Corrects && !ran ? 1 : 0;
            runs += hold.Corrects ? 1 : 0;
        }
        Assert.InRange(starts, 3, 40);
        Assert.InRange(runs / (double)pictures, 0.01, 0.4);
    }

    [Fact]
    public void Shut_it_lies_where_it_hung()
    {
        (string _, Vector3 from, Quaternion lies) = Plates[0];
        var hold = new PlateHold(from, lies);
        for (double now = 0; now < 5; now += Picture)
            hold.Move(1, now);
        Assert.Equal((from, lies), hold.Hold(from, lies, 0, Lift));
    }

    /// <summary>Each picture of a plate that stands open while a ship goes through, for ten seconds.</summary>
    private static IEnumerable<(Vector3 At, Quaternion Turned)> Passing(Vector3 from, Quaternion lies)
    {
        var pressure = new CorePressure();
        var hold = new PlateHold(from, lies);
        for (double now = 0; now < 18; now += Picture)
        {
            pressure.Move(Lamp.Active, now > 8, now);
            hold.Move(pressure.Now, now);
            if (now > 7)
                yield return hold.Hold(from + lies * Vector3.UnitX * (float)Lift, lies, 1, Lift);
        }
    }

    private static double Angle(Quaternion a, Quaternion b) => Math.Acos(Math.Clamp(Vector3.Dot(a * Vector3.UnitY, b * Vector3.UnitY), -1, 1)) * 180 / Math.PI;
}
