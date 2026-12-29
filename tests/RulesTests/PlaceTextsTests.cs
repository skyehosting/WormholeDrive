using System.Globalization;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class PlaceTextsTests
{
    private static readonly WormholeConfig Rules = new();

    public PlaceTextsTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    [Theory]
    [InlineData(1200, 0, false, "Goal: Caligo, 1,200 km. Point anywhere: you come out about 1 km from it.")]
    [InlineData(1200, 19_400, false, "Goal: Caligo, 1,200 km. Point anywhere: you come out about 19 km above it, where the gravity ends.")]
    [InlineData(6, 0, false, "Goal: Caligo, 6 km. Too near for a jump: fly there.")]
    [InlineData(3380, 0, false, "Goal: Caligo, 3,380 km. Too far for this generator: 2 jumps.")]
    [InlineData(2004, 0, false, "Goal: Caligo, 2,010 km. Too far for this generator: 2 jumps.")]
    [InlineData(3380, 0, true, "Goal: Caligo, 3,380 km. This jump: 2,000 km towards it, then one more.")]
    [InlineData(1200, 0, true, "Goal: Caligo, 1,200 km. Point anywhere: you come out about 1 km from it.")]
    public void The_panel_says_what_the_next_jump_does(double km, double above, bool towards, string text) =>
        Assert.Equal(text, PlaceTexts.Goal("Caligo", NextJump.To(km, Rules, towards), 1000, above, Rules));

    [Fact]
    public void Whoever_arrives_reads_how_far_it_is_and_where_its_zone_begins()
    {
        Assert.Equal("Vallation Station: 0.9 km. Its safe zone begins 0.7 km ahead.", PlaceTexts.Arrived("Vallation Station", 900, 200));
        Assert.Equal("Home: 0.7 km.", PlaceTexts.Arrived("Home", 712, 0));
        Assert.Equal("Vallis Reach: 19 km. Its safe zone begins 19 km ahead.", PlaceTexts.Arrived("Vallis Reach", 19_200, 200));
    }

    [Theory]
    [InlineData(1380, "Caligo: 1,380 km left. One more jump.")]
    [InlineData(3400, "Caligo: 3,400 km left. 2 more jumps.")]
    [InlineData(8, "Caligo: 8 km left. Fly there.")]
    public void After_a_leg_one_reads_what_is_left(double left, string text) => Assert.Equal(text, PlaceTexts.Closer("Caligo", left, Rules));

    [Fact]
    public void Finding_and_marking_places_is_said_in_one_line()
    {
        Assert.Equal("Discovered: Vallation Station. 7 of 19 stations known.", PlaceTexts.Discovered("Vallation Station", 7, 19));
        Assert.Equal("You have 20 points. Delete one first.", PlaceTexts.TooManyPoints(20));
        Assert.Equal("You have 1 point. Delete one first.", PlaceTexts.TooManyPoints(1));
        Assert.Equal("Point set: Home.", PlaceTexts.PointSet("Home"));
    }
}
