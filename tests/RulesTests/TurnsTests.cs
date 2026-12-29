using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class TurnsTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(5000)]
    public void Everybody_has_a_turn_every_five_seconds_and_never_many_at_once(int many)
    {
        var turns = new Turns<int>(5);
        int[] all = Enumerable.Range(0, many).ToArray(), had = new int[many];
        int most = 0;
        for (int frame = 0; frame < 60 * 50; frame++)
        {
            List<int> turn = turns.Now(1000 + frame / 60.0, () => all);
            most = Math.Max(most, turn.Count);
            foreach (int one in turn)
                had[one]++;
        }
        Assert.All(had, n => Assert.InRange(n, 9, 11)); // in 50 seconds
        Assert.InRange(most, 1, 1 + many / 200);
    }

    [Fact]
    public void A_slow_server_and_a_clock_set_back_leave_nobody_out()
    {
        var turns = new Turns<int>(5);
        int[] all = Enumerable.Range(0, 40).ToArray();
        var had = new HashSet<int>();
        for (int frame = 0; frame < 20; frame++)
            had.UnionWith(turns.Now(100 + frame * 0.5, () => all));
        Assert.Equal(40, had.Count);
        had.Clear();
        for (int frame = 0; frame < 300; frame++)
            had.UnionWith(turns.Now(frame / 60.0, () => all));
        Assert.Equal(40, had.Count);
    }

    [Fact]
    public void Nobody_there_is_no_trouble() => Assert.Empty(new Turns<int>(5).Now(1, () => []));
}
