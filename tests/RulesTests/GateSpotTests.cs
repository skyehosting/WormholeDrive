using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The gates of the station network, told to stand just outside the shield (a distance of 0), and at a fixed distance.</summary>
public class GateSpotTests
{
    private static readonly Vector3D Station = new(1000, 0, 0), Other = new(1000, 0, -500_000);
    private static readonly (Vector3D, double) Shield = (Station, 600);

    private static GateSpot Spot(double fromCentre, (Vector3D, double)? shield, StationMark? seen) => GateSpot.Of(Station, Other, fromCentre, 30, shield, seen);
    private static double Away(GateSpot spot) => (spot.Centre - Station).Length();

    [Fact]
    public void A_station_that_is_put_away_has_its_gate_outside_the_shield_it_was_last_seen_with()
    {
        GateSpot spot = Spot(0, null, new StationMark(Station, 600));
        Assert.Equal(630, Away(spot), 3);
        Assert.False(spot.Guessed);
        Assert.Equal(630, Away(Spot(0, Shield, null)), 3); // as when it is loaded
    }

    [Fact]
    public void A_gate_put_up_by_a_guess_moves_once_when_the_shield_is_seen()
    {
        GateSpot guess = Spot(0, null, null), seen = Spot(0, Shield, null);
        Assert.Equal(180, Away(guess), 3);
        Assert.True(guess.Outdated(seen));
        Assert.False(guess.Outdated(guess));
        Assert.False(seen.Outdated(seen));
        Assert.False(seen.Outdated(guess));                                    // (put away again: it stays)
        Assert.False(guess.Outdated(Spot(0, (Station, GateSpot.UnseenShield), null))); // guessed right
    }

    [Fact]
    public void At_a_fixed_distance_the_shield_changes_nothing()
    {
        GateSpot unseen = Spot(1000, null, null), loaded = Spot(1000, Shield, null);
        Assert.Equal(1000, Away(unseen), 3);
        Assert.Equal(unseen, loaded);
        Assert.Equal(unseen, Spot(1000, null, new StationMark(Station + new Vector3D(0, 50, 0), 600)));
        Assert.False(unseen.Outdated(loaded));
    }
}
