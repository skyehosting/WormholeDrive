using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

public class PartMatchTests
{
    private const string Settings = "settings", Power = "power", Light = "light";

    private static Guid Id(int number) => new(number, 0, 0, new byte[8]);

    private static (Guid, string?)[] Parts(params (int Id, string? Kind)[] parts) => [.. parts.Select(p => (Id(p.Id), p.Kind))];

    [Fact]
    public void Parts_that_go_by_the_same_ID_keep_it()
    {
        var saved = Parts((1, Power), (2, Settings), (3, null));
        Assert.Equal([Id(1), Id(2), Id(3)], PartMatch.Renamed(saved, Parts((2, Settings), (1, Power), (4, null))));
    }

    [Fact]
    public void A_part_under_another_ID_is_known_by_what_it_keeps()
    {
        var saved = Parts((1, Power), (2, Settings));
        Assert.Equal([Id(1), Id(9)], PartMatch.Renamed(saved, Parts((1, Power), (9, Settings), (5, Light))));
    }

    [Fact]
    public void Two_of_a_kind_that_cannot_be_told_apart_are_left_alone()
    {
        var saved = Parts((1, Light), (2, Light), (3, Power));
        Assert.Equal([Id(1), Id(2), Id(3)], PartMatch.Renamed(saved, Parts((8, Light), (9, Light), (3, Power))));
        Assert.Equal([Id(1), Id(2), Id(3)], PartMatch.Renamed(saved, Parts((8, Light), (3, Power))));
    }

    [Fact]
    public void One_of_two_that_kept_its_ID_leaves_the_other_no_doubt() =>
        Assert.Equal([Id(1), Id(9)], PartMatch.Renamed(Parts((1, Light), (2, Light)), Parts((1, Light), (9, Light))));

    [Fact]
    public void Each_part_is_found_wherever_it_stood()
    {
        var saved = Parts((1, Power), (2, null), (3, Settings));
        Assert.Equal([2, 0, -1, 1], PartMatch.Places(saved, Parts((3, Settings), (1, Power), (4, Light), (2, null))));
    }

    [Fact]
    public void A_part_of_the_same_ID_that_keeps_something_else_now_starts_anew() => Assert.Equal([-1], PartMatch.Places(Parts((1, Power)), Parts((1, Settings))));
}
