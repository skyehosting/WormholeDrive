using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The mask behind an opening and in the tunnel: drawn only where something solid stands behind, and never popping in or out.</summary>
public class MaskTests
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.37)]
    [InlineData(0.999)]
    [InlineData(1.42)]
    [InlineData(2.4)]
    [InlineData(2.6)]
    public void The_stage_is_read_back_as_it_was(double stage)
    {
        uint bits = MouthBits.Pack(stage);
        Assert.InRange(MouthBits.Stage(bits), stage - 0.0005, stage + 0.0005);
        Assert.Equal(0u, bits & ~0x3FFFu); // (the seed and the bolt have the bits above)
        Assert.Equal(0.0, MouthBits.PassingDeep(bits));
    }

    [Fact]
    public void Held_open_it_is_exactly_one_and_says_how_deep_the_ship_reaches()
    {
        Assert.Equal(1.0, MouthBits.Stage(MouthBits.Pack(1)));
        Assert.Equal(0.0, MouthBits.PassingDeep(MouthBits.Pack(1)));
        foreach (double deep in new[] { 0.0, 0.05, 1.3, 2.9, 7.99 })
        {
            uint bits = MouthBits.Pack(1, 3, deep);
            Assert.Equal(1.0, MouthBits.Stage(bits));
            Assert.InRange(MouthBits.PassingDeep(bits), Math.Max(deep, 0.1), deep + 1 / 7.875 + 1e-9); // never short of the ship
            Assert.Equal(0u, bits & ~0x3FFFu);
        }
        Assert.Equal(8.0, MouthBits.PassingDeep(MouthBits.Pack(1, 3, 40)), 1); // as deep as the shroud reaches, and no deeper
        Assert.Equal(0.0, MouthBits.PassingDeep(MouthBits.Pack(1, 3, double.NaN)));
    }

    [Fact]
    public void How_much_of_the_mask_is_drawn_rides_along()
    {
        for (int level = 0; level < 4; level++)
        {
            uint bits = MouthBits.Pack(0.6, level);
            Assert.Equal((level + 1) / 4.0, MouthBits.Share(bits));
            Assert.InRange(MouthBits.Stage(bits), 0.5995, 0.6005);
            Assert.Equal(1.0, MouthBits.Stage(MouthBits.Pack(1, level, 2)));
        }
    }

    [Fact]
    public void The_mask_comes_and_goes_a_quarter_at_a_time()
    {
        var fade = new MaskFade();
        Assert.False(fade.On);
        var seen = new List<int>();
        for (int frame = 0; frame < 30; frame++)
        {
            fade.Step(true, 1 / 60.0);
            if (fade.On && (seen.Count == 0 || seen[^1] != fade.Level))
                seen.Add(fade.Level);
        }
        Assert.Equal(new[] { 0, 1, 2, 3 }, seen);       // every step on the way, none skipped
        Assert.Equal(1.0, fade.Share, 6);               // all there within a third of a second
        for (int frame = 0; frame < 17; frame++)
            fade.Step(false, 1 / 60.0);
        Assert.True(fade.On);                           // not gone at once
        for (int frame = 0; frame < 3; frame++)
            fade.Step(false, 1 / 60.0);
        Assert.False(fade.On);
        fade.Set(true);
        Assert.Equal(3, fade.Level);
        fade.Step(false, double.NaN);                   // a frame that went wrong changes nothing
        Assert.Equal(3, fade.Level);
    }

    private static readonly Vector3D Axis = Vector3D.Normalize(new Vector3D(0.2, 0.1, -1));

    [Fact]
    public void Only_what_stands_behind_the_opening_in_the_view_through_it_counts()
    {
        Vector3D eye = Axis * -500; // 500 m before an opening of 60 m
        Vector3D aside = Vector3D.Normalize(Vector3D.Cross(Axis, new Vector3D(0, 1, 0)));
        Assert.True(Sight.Behind(eye, Axis, 80, Axis * 300, 50));                      // right behind it
        Assert.True(Sight.Behind(eye, -Axis, 80, Axis * 3000, 50));                    // far behind it (the axis either way)
        Assert.False(Sight.Behind(eye, Axis, 80, Axis * -200, 50));                    // in front of it, nearer the eye
        Assert.False(Sight.Behind(eye, Axis, 80, Axis * 300 + aside * 600, 50));       // behind, but seen beside it
        Assert.True(Sight.Behind(eye, Axis, 80, Axis * 300 + aside * 200, 80));        // its edge is in the view through it
        Assert.True(Sight.Behind(eye, Axis, 80, Axis * -20, 50));                      // reaches past the plane
        Assert.True(Sight.Behind(Axis * -30, Axis, 80, Axis * 300 + aside * 2000, 50)); // so close to it that it is all there is to see
        Assert.False(Sight.Behind(Axis * -30, Axis, 80, Axis * -300, 50));             // (but nothing on the eye's own side)
        Assert.False(Sight.Behind(aside * 500, Axis, 80, Axis * 300, 50));             // exactly edge on
        Assert.True(Sight.Behind(Axis * 400, Axis, 80, Axis * -900, 100));             // from behind, the other side is behind
    }

    [Fact]
    public void From_the_tunnel_only_the_outside_is_seen_and_only_through_the_hole()
    {
        Vector3D way = Axis, x = Vector3D.Normalize(Vector3D.Cross(way, new Vector3D(0, 1, 0))), y = Vector3D.Cross(way, x);
        Vector3D eye = way * 20;                                                      // just in, 20 m past an opening of 60 m
        Vector3D Half(double a) => x * a;
        Vector3D HalfY(double a) => y * a;
        Vector3D HalfZ(double a) => way * a;
        Assert.False(Sight.ThroughTheHole(eye, way, 60, way * 400, Half(50), HalfY(50), HalfZ(50)));        // all of it in the tunnel's side
        Assert.True(Sight.ThroughTheHole(eye, way, 60, way * -400, Half(50), HalfY(50), HalfZ(50)));        // behind the ship, in view
        Assert.False(Sight.ThroughTheHole(eye, way, 60, way * -400 + x * 2000, Half(50), HalfY(50), HalfZ(50))); // far off to the side
        Assert.True(Sight.ThroughTheHole(eye, way, 60, way * 100 + x * 150, Half(80), HalfY(80), HalfZ(150))); // reaches out, and that is seen
        Assert.False(Sight.ThroughTheHole(eye, way, 60, way * 100 + x * 300, Half(80), HalfY(80), HalfZ(150))); // reaches out just past what the hole shows
        Assert.False(Sight.ThroughTheHole(eye, way, 60, way * 100 + x * 1500, Half(80), HalfY(80), HalfZ(150))); // reaches out where it can't be seen
        Assert.True(Sight.ThroughTheHole(way * -5, way, 60, way * 400, Half(50), HalfY(50), HalfZ(50)));    // not in the tunnel at all
        // Round a big box the hole is seen whole: the box all round it, nothing of it in front.
        Assert.True(Sight.ThroughTheHole(eye, way, 60, way * -10, Half(500), HalfY(500), HalfZ(5)));
        Assert.Equal((-150.0, 250.0), Sight.Along(way * 50, Half(80), HalfY(20), HalfZ(200), way));
    }

    [Fact]
    public void Stations_never_go_through_and_bystanders_only_as_they_really_pass()
    {
        static PassRole Role(double? through, bool station = false, bool own = false, bool aboard = false, bool carried = false, bool behind = false, bool moved = false) =>
            Passer.Of(station, own, aboard, carried, behind, through, moved);
        Assert.Equal(PassRole.Station, Role(50, station: true, own: true, aboard: true, carried: true, moved: true));
        Assert.Equal(PassRole.Through, Role(0, own: true, aboard: true, behind: true));    // the player's own, on their own trip: wherever it is
        Assert.Equal(PassRole.Through, Role(0, carried: true));                            // seated in a ship that goes through
        Assert.Equal(PassRole.Stands, Role(40, behind: true));                             // was behind it already
        Assert.Equal(PassRole.Stands, Role(0.1));                                          // parked half through it
        Assert.Equal(PassRole.Stands, Role(-30));                                          // flying out the wrong way
        Assert.Equal(PassRole.Through, Role(30));                                          // another ship flying in
        Assert.Equal(PassRole.Through, Role(0, moved: true));                              // and staying in once it has
        Assert.Equal(PassRole.Through, Role(null));                                        // nobody knows: as it always was
    }

    [Fact]
    public void At_somebody_elses_opening_the_players_own_ship_is_one_like_any_other()
    {
        Assert.Equal(PassRole.Stands, Passer.Of(false, own: true, aboard: false, false, behindAtFirst: true, 0, false));    // it stood behind it: seen, all of it
        Assert.Equal(PassRole.Stands, Passer.Of(false, own: true, aboard: false, false, behindAtFirst: false, 0, false));   // or stands beside it
        Assert.Equal(PassRole.Through, Passer.Of(false, own: true, aboard: false, false, behindAtFirst: false, 30, false)); // steered in from afar, the player not aboard
    }

    [Fact]
    public void Only_the_open_end_is_masked_once_the_tunnels_side_is_clear()
    {
        static uint Bits(float size) => BitConverter.SingleToUInt32Bits(size);
        Assert.Equal(0x500u, Bits(TunnelRoute.PackSize(105, TunnelAnchor.Entrance, 0, 13, masked: true, outsideOnly: true)) & 0x5FCu);
        Assert.Equal(0x100u, Bits(TunnelRoute.PackSize(105, TunnelAnchor.Entrance, 0, 13, masked: true)) & 0x5FCu);
        Assert.Equal(0u, Bits(TunnelRoute.PackSize(105, TunnelAnchor.Entrance, 0, 13, outsideOnly: true)) & 0x5FCu); // (not masked at all: in the lanes)
        Assert.NotEqual(0x500u, Bits(TunnelRoute.PackSize(105, TunnelAnchor.ShipEntranceBehind, 4, 5, masked: true, outsideOnly: true)) & 0x5FCu);
    }

    [Fact]
    public void The_tunnel_is_told_again_once_the_frames_hiding_is_known()
    {
        static uint Bits(float size) => BitConverter.SingleToUInt32Bits(size);
        float masked = TunnelRoute.PackSize(105, TunnelAnchor.Exit, 0, 3, flies: true, masked: true);
        Assert.Equal(0x400u, Bits(TunnelRoute.Remask(masked, true)) & 0x400u);
        Assert.Equal(Bits(masked) | 0x400u, Bits(TunnelRoute.Remask(masked, true)));          // nothing else of it changes: still landed, still masked
        Assert.Equal(masked, TunnelRoute.Remask(TunnelRoute.Remask(masked, true), false));
        float lane = TunnelRoute.PackSize(105, TunnelAnchor.ShipExitAhead, 12, 5);
        Assert.Equal(lane, TunnelRoute.Remask(lane, true));                                   // in a lane: nothing to say
        float unmasked = TunnelRoute.PackSize(105, TunnelAnchor.Entrance, 0, 0);
        Assert.Equal(unmasked, TunnelRoute.Remask(unmasked, true));
    }

    [Fact]
    public void A_stations_blocks_stand_as_rock_does()
    {
        Vector3D way = Axis, x = Vector3D.Normalize(Vector3D.Cross(way, new Vector3D(0, 1, 0))), y = Vector3D.Cross(way, x);
        const double radius = 60;
        var face = new RockFace(way, radius);
        // A wall of 2.5 m blocks 90 m behind the opening, and one block before it: that one is none of the rock behind.
        for (int i = -40; i <= 40; i++)
            for (int j = -40; j <= 40; j++)
                face.AddBox(way * 90 + x * (i * 2.5) + y * (j * 2.5), x * 1.25, y * 1.25, way * 1.25);
        face.AddBox(way * -30, x * 1.25, y * 1.25, way * 1.25);
        Assert.InRange(face.Clear!.Value, 1.3, 88.75 / radius);
        Assert.InRange(face.Closed!.Value, 88.75 / radius - 0.1, 90 / radius);
        // One great block, wider than a cell of the face: it covers all the cells it stands in front of.
        var big = new RockFace(way, radius);
        big.AddBox(way * 200, x * 90, y * 90, way * 10);
        Assert.InRange(big.Closed!.Value, 190 / radius - 0.2, 200 / radius);
        Assert.Null(new RockFace(way, radius).Closed);
    }
}
