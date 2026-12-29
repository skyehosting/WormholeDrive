using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class StationSightTests
{
    private static readonly Vector3D At = new(13800, -48600, -304500);

    [Fact]
    public void The_middle_is_where_the_gates_face_else_the_zones_as_last_seen_else_the_fast_travel_point()
    {
        Vector3D zone = At + new Vector3D(40, 0, 0), round = At + new Vector3D(0, 30, 0);
        var seen = new StationMark(zone, 200);
        Assert.Equal((At, 0.0), Of(null, null));
        Assert.Equal((zone, 200.0), Of(seen, null));
        Assert.Equal((round, 250.0), Of(seen, round)); // (the zone lies 50 m beside that: it reaches so much further)

        (Vector3D, double) Of(StationMark? mark, Vector3D? gates) => StationSight.Place("Vallation Station", At, mark, gates, [], false) is var place ? (place.Middle, place.Zone) : default;
    }

    [Fact]
    public void A_players_wide_zone_near_a_station_is_not_taken_for_its_own()
    {
        (Vector3D, double) own = (At + new Vector3D(0, 100, 0), 200), wide = (At + new Vector3D(2300, 0, 0), 2000);
        Assert.Equal(own, StationSight.ZoneOf(At, [wide, own]));
        Assert.Null(StationSight.ZoneOf(At, [wide])); // its own isn't loaded
        Assert.Null(StationSight.ZoneOf(At, []));
    }
}
