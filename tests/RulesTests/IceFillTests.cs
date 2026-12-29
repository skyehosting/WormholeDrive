using System.Globalization;
using System.Text.Json;
using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>How much ice a drive pulls into its own storage: what its heat still takes, and no more, for others live off the same ice.</summary>
public class IceFillTests
{
    [Theory]
    [InlineData(9_000, 1_050, 1_050)]
    [InlineData(9_000, 1_050.2, 1_051)]
    [InlineData(9_000, 12_000, 9_000)]      // more than fits: the rest follows as this is melted
    [InlineData(9_000, 0, 0)]
    [InlineData(9_000, -3, 0)]              // what was taken out to melt already is more than that
    [InlineData(9_000, double.PositiveInfinity, 9_000)]
    public void What_the_heat_takes_belongs_into_it(double most, double heat, double wanted) => Assert.Equal(wanted, IceFill.Wanted(most, heat));

    [Theory]
    [InlineData(0, 1_050, true)]
    [InlineData(1_025, 1_050, true)]
    [InlineData(1_026, 1_050, false)]       // a handful is missing: that isn't worth a move
    [InlineData(1_050, 1_050, false)]
    [InlineData(5_000, 1_050, false)]       // put in by hand: it melts that first
    [InlineData(12, 12, false)]
    [InlineData(0, 12, true)]               // the last few kilograms are fetched all the same
    public void It_fills_up_what_is_missing(double holds, double wanted, bool due) => Assert.Equal(due, IceFill.Due(holds, wanted, IceFill.Next(0, wanted)));

    [Theory]
    [InlineData(0.4, 1_000, 25)]            // a lot at a time
    [InlineData(0.4, 12, 12)]               // no more than there is to melt
    [InlineData(2_500, 9_000, 2_500)]       // a server's own figures: a degree costs ten times the ice
    [InlineData(3.2, 1, 4)]
    public void It_melts_a_handful_at_a_time(double now, double heat, double next) => Assert.Equal(next, IceFill.Next(now, heat));

    /// <summary>What a gate goes on heating counts for as long as its opening asks for coolant; a wormhole that heats nothing any more counts for nothing, however long.</summary>
    [Fact]
    public void What_is_still_to_come_has_an_end()
    {
        Assert.Equal(100 + 0.5 * IceFill.GateAhead, CoreHeat.ToCome(new HeatState(100), 0.5, IceFill.GateAhead));
        Assert.Equal(100, CoreHeat.ToCome(new HeatState(100), 0, double.PositiveInfinity));
    }

    /// <summary>What fits into it carries every generator far over the two seconds between two looks at the containers (Coolant.cs), at the most ice it can use: the straight way out of them is only for a server's own figures.</summary>
    [Theory]
    [InlineData(DriveSize.Performance)]
    [InlineData(DriveSize.Industrial)]
    [InlineData(DriveSize.Military)]
    [InlineData(DriveSize.PrototechPerformance)]
    [InlineData(DriveSize.PrototechIndustrial)]
    [InlineData(DriveSize.PrototechMilitary)]
    public void It_lasts_far_longer_than_the_time_between_two_looks(DriveSize size)
    {
        WormholeConfig rules = new WormholeConfig().For(size);
        double second = rules.Drive.CoolingPerSecond * new CoreHeat(rules).Load(rules.MaxMouthMetres) * rules.IcePerDegree, most = Most(size);
        Assert.True(most > 20 * second, $"{second:N0} kg a second out of {most:N0}");
    }

    /// <summary>One longest jump of the ship it is made for (tools/content/drives/ice_storage.py), give or take what a pilot sets.</summary>
    [Theory]
    [InlineData(DriveSize.Performance, 20)]
    [InlineData(DriveSize.Industrial, 50)]
    [InlineData(DriveSize.Military, 120)]
    [InlineData(DriveSize.PrototechPerformance, 30)]
    [InlineData(DriveSize.PrototechIndustrial, 75)]
    [InlineData(DriveSize.PrototechMilitary, 180)]
    public void A_full_one_is_enough_for_the_longest_jump_of_the_ship_it_is_for(DriveSize size, double shipMetres)
    {
        WormholeConfig rules = new WormholeConfig().For(size);
        double ice = JumpQuote.For(rules, rules.Drive.MaxKm, shipMetres * rules.MouthScale, 0).Ice, most = Most(size);
        Assert.InRange(ice, 0.85 * most, most);
    }

    /// <summary>The readmes and the block's own description say how much fits in, in words of their own: they must not be behind.</summary>
    [Fact]
    public void All_that_says_how_much_fits_in_is_right()
    {
        string readme = Read("README.md"), more = Read("docs", "README.md"), wiki = Read("docs", "wiki.html");
        foreach (DriveSize size in new[] { DriveSize.Performance, DriveSize.Industrial, DriveSize.Military, DriveSize.PrototechPerformance, DriveSize.PrototechIndustrial, DriveSize.PrototechMilitary, DriveSize.StationCage, DriveSize.StationVessel })
        {
            string most = Most(size).ToString("N0", CultureInfo.InvariantCulture);
            Assert.True(size.IsStation() || readme.Contains($"° | {most} kg | "), $"README.md: {size} holds {most} kg");
            Assert.True(more.Split("**Its own storage**")[1].Split("**Hydrogen**")[0].Contains(most), $"docs/README.md: {size} holds {most} kg");
            Assert.True(wiki.Contains($"<td>{most} kg</td>"), $"{size} holds {most} kg: run dotnet run -c Release --project tools/wiki");
            string told = Read("WormholeContent", "Content", "Texts", "WormholeDrive.loc-texts").Split($"\"WormholeDrive{size}Description\"")[1].Split('\n')[0];
            Assert.True(told.Contains($"up to {most} kg at a time into its own storage"), $"the description: {size} holds {most} kg");
        }
    }

    /// <summary>What fits into it, by the content that goes into the game.</summary>
    private static double Most(DriveSize size)
    {
        using JsonDocument read = JsonDocument.Parse(Read("WormholeContent", "Content", "Blocks", "WormholeDrive", $"WormholeDrive{size}_IceStorage.def"));
        return read.RootElement.GetProperty("$Value").GetProperty("MaxMass").GetDouble();
    }

    private static string Read(params string[] file) => File.ReadAllText(Path.Combine([AppContext.BaseDirectory.Split(Path.DirectorySeparatorChar + "tests" + Path.DirectorySeparatorChar)[0], .. file]));
}
