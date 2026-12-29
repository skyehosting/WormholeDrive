using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class DockShiftTests
{
    private static readonly Vector3 Seat = new(3, -2, 14);

    private static bool Shifted(Vector3 by, float degrees = 0) => DockShift.Shifted(DockShift.Between(Seat, Quaternion.Identity,
        Seat + by, Quaternion.CreateFromAxisAngle(Vector3.Up, degrees * MathF.PI / 180)));

    [Fact]
    public void A_ship_that_sits_where_it_sat_is_no_news()
    {
        Assert.False(Shifted(Vector3.Zero));
        Assert.False(Shifted(new Vector3(0.01f, 0, 0.02f), 0.1f));
    }

    [Fact]
    public void One_that_came_out_beside_its_dock_is()
    {
        Assert.True(Shifted(new Vector3(7.98f, 0, 0)));
        Assert.True(Shifted(new Vector3(0, 0.2f, 0)));
        Assert.True(Shifted(Vector3.Zero, 3));
    }

    [Fact]
    public void One_that_undocked_and_flew_off_is_not() => Assert.False(Shifted(new Vector3(400, 0, 0), 90));

    [Fact]
    public void The_same_turn_told_the_other_way_round_is_no_shift() =>
        Assert.False(DockShift.Shifted(DockShift.Between(Seat, Quaternion.Identity, Seat, new Quaternion(0, 0, 0, -1))));
}
