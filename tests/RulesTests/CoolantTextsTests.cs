using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What a panel says of its ice, whether the drive has a storage of its own or not.</summary>
public class CoolantTextsTests
{
    private static readonly CoolantPlan Either = new(CoolantKind.Ice, CoolantKind.Hydrogen), IceOnly = new(CoolantKind.Ice, null), HydrogenOnly = new(CoolantKind.Hydrogen, null);

    [Fact]
    public void What_is_in_the_generator_stands_beside_the_whole_and_only_if_there_is_any()
    {
        Assert.Equal($"Available coolant: {23_400:N0} kg ice ({3_500:N0} in the generator) / {1_200:N0} L hydrogen", CoolantTexts.Available(23_400, 3_500, 1_200));
        Assert.Equal($"Available coolant: {23_400:N0} kg ice / 0 L hydrogen", CoolantTexts.Available(23_400, 0, 0));
        Assert.Equal("Available coolant: 0 kg ice / 0 L hydrogen", CoolantTexts.Available(0.2, 0.2, 0)); // (a crumb that is melting)
    }

    [Fact]
    public void Where_ice_can_be_is_said_as_it_is_for_this_generator()
    {
        Assert.Equal("It needs ice, in the generator or in a container joined to it, or hydrogen in the tanks.", CoolantTexts.Wanted(Either, stores: true));
        Assert.Equal("It needs ice, in the generator or in a container joined to it.", CoolantTexts.Wanted(IceOnly, stores: true));
        Assert.Equal("It needs ice in a container joined to the generator, or hydrogen in the tanks.", CoolantTexts.Wanted(Either, stores: false));
        Assert.Equal("It needs ice in a container joined to the generator.", CoolantTexts.Wanted(IceOnly, stores: false));
        Assert.All([true, false], stores => Assert.Equal("It needs hydrogen in the tanks.", CoolantTexts.Wanted(HydrogenOnly, stores)));
    }

    [Fact]
    public void The_debug_button_says_where_the_ice_went()
    {
        Assert.Equal($"Put {10_000:N0} kg ice in the generator and 2 containers...", CoolantTexts.PutIn(3_500, 6_500, 2));
        Assert.Equal($"Put {10_000:N0} kg ice in the generator...", CoolantTexts.PutIn(10_000, 0, 1));
        Assert.Equal($"Put {10_000:N0} kg ice in 1 container...", CoolantTexts.PutIn(0, 10_000, 1));
        Assert.Equal($"Put {10_000:N0} kg ice in 1 container...", CoolantTexts.PutIn(null, 10_000, 1));
        Assert.Equal("The generator is full of ice, and no container touches it.", CoolantTexts.PutIn(0, 0, 0));
        Assert.Equal("The generator is full of ice, and so is what touches it.", CoolantTexts.PutIn(0, 0, 1));
        Assert.Equal("The container beside the generator is full, or doesn't take ice.", CoolantTexts.PutIn(null, 0, 1));
        Assert.Equal("No container touches the generator. Put one against any of its walls.", CoolantTexts.PutIn(null, 0, 0));
    }

    /// <summary>The game counts litres and kilograms in millionths. A crumb of heat that is less than that was no reason to turn to the ice, and to pull tonnes of it aboard.</summary>
    [Fact]
    public void A_drive_that_got_all_it_asked_for_leaves_its_backup_alone()
    {
        foreach (double asked in new[] { 35.123456789, 0.2000004, 0.0000004, 0 })
            Assert.True(CoolantPlan.Served(asked, Math.Floor(asked * 1e6 + 0.5) / 1e6), $"{asked}");
        Assert.False(CoolantPlan.Served(0.2, 0.1));
        Assert.False(CoolantPlan.Served(0.2, 0));
    }
}
