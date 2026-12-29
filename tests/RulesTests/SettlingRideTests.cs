using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Client;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What the ride tells the pictures of the other ships (ShipsFlyOn) in the lane, and how the tunnel waits for one beside the player. (In one collection with <see cref="RideTests"/>.)</summary>
[Collection("Ride")]
public class SettlingRideTests
{
    private static readonly Vector3D Way = new(0, 0, -1), Right = new(1, 0, 0);
    private const double Aside = 20, Seconds = 12;

    /// <summary>How far aside of the ship's own line the tunnel's middle is, second by second, for a ship that went in 20 m aside of the opening's.</summary>
    private static List<(double T, double Off, double Entrance, double Exit, double Left)> Trip(double waits)
    {
        MouthView entrance = new(new Vector3D(1e6, 2e5, -3e5), Way, 60), exit = new(new Vector3D(1e6, 2e5, -13e5), Way, 60);
        var ride = new RideView(new FieldMaterial(), new SoundBoard(), null, 1f);
        ride.Begin(new RideNews(9, 7, Way, 1, 2, -Way * 70 - Right * Aside, 70, 60, 60, 100, 100, 1000, Seconds, 0));
        var all = new List<(double, double, double, double, double)>();
        for (int i = 0; i <= 11 * 60; i++)
        {
            double t = i / 60.0;
            ride.Waits = t < waits;
            Vector3D ship = TransitLanes.PositionOf(7) + Way * 100 * t;
            ride.Tick(100 + t, ship, id => id == 1 ? entrance : exit, out _, new Pose(ship, Quaternion.Identity));
            var now = ride.InLaneNow!.Value;
            all.Add((t, now.Line.Aside(ship).Length(), now.Entrance, now.Exit, now.Left));
        }
        return all;
    }

    [Fact]
    public void With_nobody_beside_it_the_tunnel_settles_round_the_ship_in_three_seconds_as_ever()
    {
        foreach ((double t, double off, double entrance, double exit, double left) in Trip(waits: 0))
        {
            double k = Math.Clamp(t / 3, 0, 1);
            Assert.Equal(Aside * (1 - k * k * (3 - 2 * k)), off, 3);
            Assert.True(entrance < 0 && exit > 0);
            Assert.Equal(Seconds - t, left, 3);
        }
    }

    [Fact]
    public void For_one_that_has_no_room_there_yet_it_waits_and_never_leaps()
    {
        List<(double T, double Off, double Entrance, double Exit, double Left)> trip = Trip(waits: 4);
        Assert.All(trip.Where(s => s.T < 4), s => Assert.Equal(Aside, s.Off, 3));
        Assert.All(trip.Zip(trip.Skip(1)), s => Assert.InRange(s.First.Off - s.Second.Off, -1e-6, 0.2));
        Assert.Equal(0, trip[^1].Off, 3);
        Assert.Equal(0, Trip(waits: 99)[^1].Off, 3); // (and in the middle in any case before the ship is let out)
    }
}
