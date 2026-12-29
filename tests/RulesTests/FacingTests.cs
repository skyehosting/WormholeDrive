using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class FacingTests
{
    private static readonly Way In = new(new Vector3D(0, 0, 0), new Vector3D(0, 0, -1)), Out = new(new Vector3D(9e5, 0, 0), new Vector3D(1, 0, 0));

    [Fact]
    public void A_ship_that_is_let_out_another_way_round_is_not_turned_in_the_picture()
    {
        var facing = new Facing();
        Quaternion ship = Flying.Frame(In.Axis), turned = Flying.Frame(Out.Axis);
        facing.Is(In, ship);
        // It is out, and faces the way of the exit; the player, still in the tunnel, doesn't know that way yet.
        facing.Step(0.016, In, null, turned, moved: true);
        Assert.True(Off(facing.In(In), ship) < 0.1);
        // Now they know it: along its own line it faces ahead as it did, and nothing turns.
        for (int i = 0; i < 60; i++)
            facing.Step(0.016, In, Out, turned, moved: false);
        Assert.True(Off(facing.In(In), ship) < 0.1);
        Assert.True(facing.Straight);
    }

    [Fact]
    public void What_is_left_over_comes_round_softly_and_then_it_is_straight()
    {
        var facing = new Facing();
        facing.Is(In, Quaternion.CreateFromAxisAngle(new Vector3(0, 1, 0), 1.5f) * Flying.Frame(In.Axis));
        Quaternion ship = Flying.Frame(In.Axis);
        facing.Step(0.016, In, In, ship, moved: true);
        Quaternion was = facing.In(In);
        double most = 0;
        int frames = 0;
        for (; !facing.Straight && frames < 1000; frames++)
        {
            facing.Step(0.016, In, In, ship, moved: false);
            most = Math.Max(most, Off(was, facing.In(In)));
            was = facing.In(In);
        }
        Assert.InRange(most, 0.1, 45 * 0.016 + 0.05); // degrees in a frame
        Assert.InRange(frames * 0.016, 1, 6);
        Assert.True(Off(facing.In(In), ship) < 0.6);
    }

    private static double Off(Quaternion a, Quaternion b) => 2 * Math.Acos(Math.Min(1, Math.Abs((double)Quaternion.Dot(a, b)))) * 180 / Math.PI;
}

public class SettlingTests
{
    [Fact]
    public void With_nobody_beside_the_player_the_tunnel_settles_just_as_it_always_did()
    {
        var settling = new Settling();
        for (int i = 0; i < 300; i++)
        {
            double t = i / 60.0, k = Math.Clamp(t / 3, 0, 1);
            Assert.Equal(k * k * (3 - 2 * k), settling.At(t, i == 0 ? 0 : 1 / 60.0, 20, wait: false), 9);
        }
    }

    [Fact]
    public void It_waits_for_one_that_has_no_room_goes_on_softly_and_is_done_before_the_trip_is()
    {
        var settling = new Settling();
        double at = 0;
        for (int i = 0; i <= 5 * 60; i++)
            at = settling.At(i / 60.0, i == 0 ? 0 : 1 / 60.0, 20, wait: true);
        Assert.Equal(0, at, 9);
        double was = at;
        for (int i = 5 * 60 + 1; i <= 10 * 60; i++, was = at)
        {
            at = settling.At(i / 60.0, 1 / 60.0, 20, wait: false);
            Assert.InRange(at - was, 0, 0.01);
        }
        Assert.Equal(1, at, 6);
        // And if there never is room it is in the middle all the same before the ship is let out.
        settling.Forget();
        for (int i = 0; i <= 19 * 60; i++)
            at = settling.At(i / 60.0, i == 0 ? 0 : 1 / 60.0, 20, wait: true);
        Assert.Equal(1, at, 6);
        // A player who comes to in the middle of a trip is in the middle at once.
        settling.Forget();
        Assert.Equal(1, settling.At(60, 0, 3600, wait: true));
    }
}
