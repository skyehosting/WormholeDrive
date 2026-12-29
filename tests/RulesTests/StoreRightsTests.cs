using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What a drive takes on a ship made of several, and what it leaves alone.</summary>
public class StoreRightsTests
{
    private const long Nobody = 0, Pilot = 1, Mate = 2, Stranger = 3, Npc = 4;

    private static bool May(long drives, long stores) => StoreRights.MayTake(drives, stores, Nobody, (a, b) => a is Pilot or Mate && b is Pilot or Mate);

    [Theory]
    [InlineData(Pilot, Pilot, true)]
    [InlineData(Pilot, Mate, true)]
    [InlineData(Pilot, Nobody, true)]
    [InlineData(Pilot, Stranger, false)]
    [InlineData(Pilot, Npc, false)]
    [InlineData(Nobody, Nobody, true)]
    [InlineData(Nobody, Stranger, false)]
    public void Only_ones_own_ones_factions_and_what_is_nobodys(long drives, long stores, bool may) => Assert.Equal(may, May(drives, stores));

    /// <summary>Pipes 1 to 5 and 6 to 8, with the sorter 100 between them; 9 hangs on nothing.</summary>
    private static readonly Dictionary<int, int[]> Pipes = new()
    {
        [1] = [2], [2] = [1, 3], [3] = [2, 4, 100], [4] = [3, 5], [5] = [4, 1], [100] = [3, 6], [6] = [100, 7], [7] = [6, 8], [8] = [7], [9] = [],
    };

    private static List<int> Starts(params int[] touching) => PipeStarts.Of(touching, n => Pipes[n], n => n == 100);

    [Fact]
    public void One_network_is_looked_through_once_however_many_of_its_pipes_touch() => Assert.Equal([1], Starts(1, 2, 3, 4, 5));

    [Fact]
    public void What_a_sorter_parts_is_begun_on_either_side()
    {
        Assert.Equal([2, 7, 9], Starts(2, 5, 7, 8, 9));
        Assert.Equal([100, 4, 6], Starts(100, 4, 5, 6)); // (the sorter itself has its own way through)
    }

    [Fact]
    public void Each_pipe_is_asked_once()
    {
        var asked = new List<int>();
        PipeStarts.Of([1, 3, 5, 6, 8], n => { asked.Add(n); return Pipes[n]; }, n => n == 100);
        Assert.Equal(asked.Distinct().Count(), asked.Count);
    }
}
