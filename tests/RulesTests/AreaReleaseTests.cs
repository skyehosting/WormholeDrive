using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>What belongs to a place in the world is let go of it before a wormhole takes it away.</summary>
public class AreaReleaseTests
{
    /// <summary>The game's area, as far as it matters here: it puts away whatever still belongs to it, wherever that is by then.</summary>
    private sealed class Area(params string[] owned)
    {
        private readonly HashSet<string> _owned = [.. owned];
        public HashSet<string> World { get; } = [.. owned, "Player's ship"];
        public string? Refuses { get; init; }
        public string? Breaks { get; init; }
        public bool Owns(string one) => _owned.Contains(one);
        public bool LetGo(string one) => one == Breaks ? throw new InvalidOperationException(one) : one != Refuses && _owned.Remove(one);
        public void PutAway() => World.ExceptWith(_owned);
    }

    [Fact]
    public void A_wreck_docked_to_a_ship_isnt_put_away_with_its_place_once_the_ship_is_gone()
    {
        var area = new Area("Wreck", "Outpost");
        Assert.Equal((1, 0), AreaRelease.LetGo(["Player's ship", "Wreck"], area.Owns, area.LetGo, _ => { }));
        area.PutAway();
        Assert.Equal(["Player's ship", "Wreck"], area.World.Order());   // the outpost never went, and goes with its place
    }

    [Fact]
    public void One_that_fails_or_is_refused_doesnt_keep_the_others()
    {
        var area = new Area("Broken", "Kept", "Wreck") { Breaks = "Broken", Refuses = "Kept" };
        var heard = new List<string>();
        Assert.Equal((1, 2), AreaRelease.LetGo(["Broken", "Kept", "Wreck"], area.Owns, area.LetGo, ex => heard.Add(ex.Message)));
        Assert.Equal(["Broken"], heard);
        area.PutAway();
        Assert.Contains("Wreck", area.World);
    }

    [Fact]
    public void Who_belongs_to_no_place_isnt_asked_about()
    {
        var area = new Area("Wreck");
        Assert.Equal((0, 0), AreaRelease.LetGo(["Player's ship"], area.Owns, _ => throw new InvalidOperationException(), _ => { }));
    }
}
