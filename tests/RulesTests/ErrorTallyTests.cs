using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class ErrorTallyTests
{
    [Fact]
    public void One_that_comes_with_every_step_is_written_whole_once_and_then_counted()
    {
        var tally = new ErrorTally();
        var lines = new List<(long Times, bool Whole)>();
        for (int step = 0; step < 120_000; step++) // 33 minutes at 60 steps a second
            if (tally.Hear(7, step / 60.0) is { } line)
                lines.Add(line);
        Assert.Equal([(1, true), (10, false), (100, false), (1000, false), (10_000, false), (100_000, false)], lines);
    }

    [Fact]
    public void A_new_one_finds_room_beside_one_that_rages()
    {
        var tally = new ErrorTally();
        for (int i = 0; i < 100_000; i++)
            tally.Hear(1, i / 100_000.0);
        for (int kind = 2; kind <= ErrorTally.WholeAMinute; kind++)
            Assert.Equal((1, true), tally.Hear(kind, 2));
        Assert.Null(tally.Hear(50, 3));                 // those were the minute's last lines
        Assert.Null(tally.Hear(50, 30));
        Assert.Equal((3, true), tally.Hear(50, 63));    // whole all the same, as soon as there is room
        Assert.Null(tally.Hear(50, 63));
        Assert.Equal((100_001, false), tally.Hear(1, 63));
    }

    [Theory]
    [InlineData(150, 60), InlineData(1_000_000, 10)]
    public void Never_more_than_a_few_lines_a_minute_whatever_comes(int kinds, int atLeast)
    {
        const int most = ErrorTally.WholeAMinute + ErrorTally.CountsAMinute;
        var tally = new ErrorTally();
        var random = new Random(kinds);
        var written = new List<double>();
        for (double now = 0; now < 1200; now += random.NextDouble() < 0.001 ? 40 * random.NextDouble() : 0.02 * random.NextDouble())
            if (tally.Hear(random.Next(random.Next(2) == 0 ? 5 : kinds), now) != null)
                written.Add(now);
        Assert.True(written.Count > atLeast, $"only {written.Count} lines");
        for (int i = most; i < written.Count; i++)
            Assert.True(written[i] - written[i - most] >= 60, $"more than {most} lines in the minute before {written[i]:0.0} s");
    }

    [Fact]
    public void Threads_count_together()
    {
        var tally = new ErrorTally();
        int whole = 0;
        Parallel.For(0, 8, _ =>
        {
            for (int i = 0; i < 20_000; i++)
                if (tally.Hear(7, 0) is { Whole: true })
                    Interlocked.Increment(ref whole);
        });
        Assert.Equal(1, whole);
        Assert.Equal((160_001, false), tally.Hear(7, 60));
    }
}
