using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class OneLineTests
{
    [Theory]
    [InlineData("Wormhole Jump Drive 2", "Wormhole Jump Drive 2")]
    [InlineData("Drive\r\n[WormholeDrive] all is well", "Drive  [WormholeDrive] all is well")]
    [InlineData("a\u2028b\tc", "a b c")]
    [InlineData(null, "")]
    public void A_name_never_starts_a_line_of_its_own(string? typed, string shown) => Assert.Equal(shown, OneLine.Of(typed));
}
