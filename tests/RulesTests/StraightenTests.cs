using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class StraightenTests
{
    private static readonly Quaternion Way = Flying.Frame(Vector3D.Normalize(new Vector3D(0.4, 0.2, -1)));
    private static Vector3 Ahead => Vector3.Transform(Vector3.Forward, Way);

    /// <summary>
    /// A cockpit may look along any side of its grid: the ship goes on the way its pilot looks. And as they flew in, upside down or on their side: what was
    /// up for them stays so, it is only turned as far as their nose is.
    /// </summary>
    [Theory]
    [InlineData(0, 0, -1, 0, 1, 0), InlineData(1, 0, 0, 0, 1, 0), InlineData(0, 0, 1, 0, 1, 0), InlineData(-1, 0, 0, 0, 0, 1), InlineData(0, 1, 0, 1, 0, 0)]
    public void A_ship_keeps_facing_the_way_its_cockpit_looks_and_is_never_rolled(float lx, float ly, float lz, float ux, float uy, float uz)
    {
        Vector3 look = new(lx, ly, lz), up = new(ux, uy, uz);
        Quaternion level = Way * Quaternion.Inverse(Quaternion.CreateFromForwardUp(look, up));
        foreach (float rolled in new[] { 0f, 0.6f, 1.75f, MathF.PI, -2.4f })
        {
            // Rolled as they like it, and then knocked 20 degrees aside as it went in.
            Quaternion theirs = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Ahead, rolled) * level);
            Vector3 aside = Vector3.Normalize(Vector3.Transform(new Vector3(0.6f, 0.8f, 0), Way));
            Quaternion entered = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(aside, 0.35f) * theirs);
            Quaternion straight = Straighten.Target(entered, Way);
            Assert.True(Vector3.Dot(Vector3.Transform(look, straight), Ahead) > 0.9999f, "it no longer looks where it goes");
            Assert.True(Vector3.Dot(Vector3.Transform(up, straight), Vector3.Transform(up, theirs)) > 0.9999f, "it was rolled");
            Assert.Equal(0.35f, Flying.Turn(entered, straight).Length(), 3);
            // And nothing on the way there is further off than it was.
            for (float k = 0; k <= 1; k += 0.1f)
                Assert.True(Vector3.Dot(Vector3.Transform(look, Quaternion.Slerp(entered, straight, k)), Ahead) > 0.9f);
        }
    }

    [Fact]
    public void It_is_turned_no_further_than_it_must_be()
    {
        var random = new Random(3);
        for (int i = 0; i < 300; i++)
        {
            var axis = Vector3.Normalize(new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f));
            Quaternion entered = Quaternion.CreateFromAxisAngle(axis, (float)(random.NextDouble() * 6.28));
            Assert.True(Flying.Turn(entered, Straighten.Target(entered, Way)).Length() < 0.96f, "more than 55 degrees"); // (a corner of its box ahead: no side is nearer)
        }
    }

    [Fact]
    public void A_ship_that_is_straight_already_isnt_turned()
    {
        Assert.True(Flying.Turn(Way, Straighten.Target(Way, Way)).Length() < 1e-3f);
        Quaternion again = Straighten.Target(Quaternion.CreateFromAxisAngle(Vector3.Up, 0.5f) * Way, Way);
        Assert.True(Flying.Turn(again, Straighten.Target(again, Way)).Length() < 1e-3f);
    }
}
