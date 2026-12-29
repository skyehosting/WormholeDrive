using WormholeDrive.Rules;
using Xunit;

public class EachInTurnTests
{
    [Fact]
    public void One_that_fails_every_frame_leaves_the_others_their_turn_and_is_told_of_once_a_minute()
    {
        var said = new List<double>();
        int failed = 0, now = 0;
        var each = new EachInTurn<long, string>((id, _, _, says) =>
        {
            Assert.Equal(2, id);
            failed++;
            if (says)
                said.Add(now);
        });
        var turns = new Dictionary<long, int> { [1] = 0, [2] = 0, [3] = 0 };
        var all = turns.Keys.ToDictionary(k => k, k => $"opening {k}").ToList();
        for (now = 0; now < 130; now++)
            each.Do(all, now, (id, _) =>
            {
                if (id == 2)
                    throw new InvalidOperationException("broken");
                turns[id]++;
            });
        Assert.Equal((130, 130, 130), (turns[1], turns[3], failed));
        Assert.Equal([0, 60, 120], said);
    }

    [Fact]
    public void Each_has_a_line_of_its_own()
    {
        var said = new List<long>();
        var each = new EachInTurn<long, int>((id, _, _, says) => { if (says) said.Add(id); });
        KeyValuePair<long, int>[] all = [new(1, 0), new(2, 0)];
        each.Do(all, 10, (_, _) => throw new InvalidOperationException());
        each.Do(all, 11, (_, _) => throw new InvalidOperationException());
        Assert.Equal([1L, 2L], said);
    }
}
