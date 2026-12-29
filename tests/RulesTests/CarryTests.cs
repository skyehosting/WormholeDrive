using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class CarryTests
{
    private static readonly Vector3D Ship = new(3.1e6, 9.9e9, -4.2e6); // (a lane is some 10,000 km away from everything)
    private static readonly Quaternion Turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.2f, 0.9f, -0.4f)), 1.9f);

    [Fact]
    public void A_ship_stays_as_it_is_down_to_a_millimetre_even_in_a_lane()
    {
        var carry = new Carry(Ship, new Vector3D(1.2e6, 3.4e5, 5e5), Turn);
        var chance = new Random(1);
        Vector3D Near() => Ship + new Vector3D(chance.NextDouble() - 0.5, chance.NextDouble() - 0.5, chance.NextDouble() - 0.5) * 300;
        for (int i = 0; i < 1000; i++)
        {
            Vector3D a = Near(), b = Near();
            Assert.InRange((a - b).Length() - (carry.Of(a) - carry.Of(b)).Length(), -1e-3, 1e-3);
        }
        Assert.Equal(carry.To, carry.Of(carry.From));
    }

    [Fact]
    public void What_stands_on_it_is_turned_with_it()
    {
        var carry = new Carry(Ship, Vector3D.Zero, Turn);
        var place = new Pose(Ship + new Vector3D(0, 10, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.7f));
        Pose drawn = carry.Of(place);
        // A point a metre ahead of it is a metre ahead of it in the picture too.
        Vector3D ahead = carry.Of(place.At + Vector3D.Transform(new Vector3D(0, 0, -1), place.Turn)), there = drawn.At + Vector3D.Transform(new Vector3D(0, 0, -1), drawn.Turn);
        Assert.InRange((ahead - there).Length(), 0, 1e-5);
    }

    [Fact]
    public void A_part_this_game_has_not_heard_of_yet_is_drawn_in_its_place_all_the_same()
    {
        var before = new Carry(new Vector3D(100, 0, 0), new Vector3D(0, 0, 50), Quaternion.Identity);
        var picture = new Picture(new Carry(Ship, new Vector3D(0, 0, 50), Quaternion.Identity), before);
        var arm = new Vector3D(0, 2, 7);
        Assert.InRange((picture.For(Ship + arm)!.Value.Of(Ship + arm) - picture.For(before.From + arm)!.Value.Of(before.From + arm)).Length(), 0, 1e-3);
        Assert.Null(picture.For(new Vector3D(-5e7, 0, 0))); // (somewhere else altogether: it is drawn where it is)
        Assert.Null((picture with { Before = null }).For(before.From));
    }
}
