using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The colours our own drives are placed in (tools/content/drives/paints.py makes them): what the game makes of them is what was designed.</summary>
public class ShipColoursTests
{
    private const float Ground = 0.494f, GameTakesOff = 0.55f; // the brightness of a plate that takes paint, and what the game takes off the paint's own (HSVDeltaColoring)

    [Fact]
    public void The_old_blocks_come_in_the_palettes_colour_as_ever() =>
        Assert.DoesNotContain(ShipColours.Own.Keys, size => size is DriveSize.Small or DriveSize.Large or DriveSize.Station);

    [Fact]
    public void Each_is_a_colour_the_games_own_menu_could_give() => Assert.All(ShipColours.Own.Values, own =>
    {
        Assert.InRange(own.H, 0, 1);
        Assert.InRange(own.S, 0, 1);
        Assert.InRange(own.V, 0, 1);
        Assert.Equal(1, own.A);
    });

    /// <summary>As bright as it looks on the plate: 0 black, 1 white.</summary>
    [Theory]
    [InlineData(DriveSize.PrototechPerformance, 0.84f, 0.90f)]
    [InlineData(DriveSize.PrototechIndustrial, 0.84f, 0.90f)]
    [InlineData(DriveSize.PrototechMilitary, 0.84f, 0.90f)]
    [InlineData(DriveSize.Performance, 0.45f, 0.55f)]
    [InlineData(DriveSize.Industrial, 0.75f, 0.85f)]
    [InlineData(DriveSize.Military, 0.28f, 0.36f)]
    public void A_drive_comes_as_bright_as_it_was_designed(DriveSize size, float from, float to) => Assert.InRange(ShipColours.Own[size].V - GameTakesOff + Ground, from, to);

    [Theory]
    [InlineData(DriveSize.PrototechPerformance), InlineData(DriveSize.PrototechIndustrial), InlineData(DriveSize.PrototechMilitary)]
    public void A_prototech_comes_white(DriveSize size)
    {
        ColorHSV own = ShipColours.Own[size];
        Assert.True(own.S < 0.05f && own.V > 0.9f, $"{own}");
    }
}
