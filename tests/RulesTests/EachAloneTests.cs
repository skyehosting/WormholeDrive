using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>One ship whose coming out fails, every time it is looked at, doesn't keep the others or the search for the stranded.</summary>
public class EachAloneTests
{
    [Fact]
    public void One_that_fails_is_given_up_and_the_others_go_on()
    {
        List<string> under = ["out", "broken", "still coming"], seen = [], failed = [];
        for (int step = 0; step < 2; step++)
            EachAlone.Step(under, one =>
            {
                seen.Add(one);
                return one == "broken" ? throw new InvalidOperationException() : one == "out";
            }, (one, _) => failed.Add(one));
        Assert.Equal(["out", "broken", "still coming", "still coming"], seen);
        Assert.Equal(["broken"], failed);
        Assert.Equal(["still coming"], under);
    }
}
