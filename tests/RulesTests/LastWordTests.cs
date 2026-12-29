using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>The last word of a drive stays in its panel only for as long as it is true.</summary>
public class LastWordTests
{
    private static bool Holds(string text, double after = 0, bool open = false) => new LastWord(text, 100).Holds(100 + after, open, 15);

    [Theory]
    [InlineData("Wormhole open for 20 s: 300 km.")]
    [InlineData("Wormhole open for 20 s to where you came from: 302 km.")]
    [InlineData("Linked to Wormhole Station Generator - Vessel 7.5 m.")]
    public void That_a_wormhole_is_open_goes_with_the_wormhole(string text)
    {
        Assert.True(Holds(text, after: 1000, open: true));
        Assert.False(Holds(text, after: 30));
    }

    [Fact]
    public void A_warning_goes_once_it_can_no_longer_be_answered()
    {
        const string Warning = "NOT ENOUGH COOLANT at the two stations together to open this gate and hold it. It will soon shut itself down. Open again within 15 s to go anyway.";
        Assert.True(Holds(Warning, after: 14));
        Assert.False(Holds(Warning, after: 16));
    }

    [Theory]
    [InlineData("The core isn't being cooled! Failsafe shuts it down in 85 s. It needs ice, in the generator or in a container joined to it.")]
    [InlineData("Wormhole Station Generator - Vessel 7.5 m is out of coolant: this generator cools the gate alone now.")]
    [InlineData("Out of coolant: Wormhole Station Generator - Cage 5 m cools the gate alone now.")]
    public void What_the_panel_says_itself_from_moment_to_moment_is_not_kept(string text) => Assert.False(Holds(text, open: true));

    [Theory]
    [InlineData("Wormhole Station Generator - Cage 5 m ran out of coolant and shut itself down.")]
    [InlineData("The core went critical and has shut down.")]
    [InlineData("Undock from the station first.")]
    public void Why_something_happened_stays_until_somebody_reads_it(string text) => Assert.True(Holds(text, after: 1e6));
}
