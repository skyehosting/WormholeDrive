using WormholeDrive.Rules;
using Xunit;

namespace WormholeDrive.Tests;

/// <summary>
/// Whole crossings, frame by frame, as every player in them sees the others (Crossings/: the server's sums, the network, the player's game). The
/// limits are those of the judge: no jump, no hard push, no two ships in one another, nobody out of the wall, nobody gone from
/// sight or out of nothing, nobody standing or flying backwards, everybody where they should be as the player comes out.
/// These are a part of all the cases there are, to take seconds: a change to the rules is to be tried on all of them (tools/crossings).
/// </summary>
public class CrossingTests
{
    /// <summary>The network, how many frames a second, and which part of the cases.</summary>
    public static TheoryData<string, double, int> All => new() { { "here", 60, 0 }, { "here", 30, 1 }, { "200 ms", 60, 2 }, { "200 ms", 30, 3 }, { "no drift", 60, 4 }, { "late news", 60, 5 } };

    private static readonly Dictionary<string, Net> Nets = new() { ["here"] = Net.Here, ["50 ms"] = Net.Near, ["200 ms"] = Net.Far, ["no drift"] = Net.Stiff, ["late news"] = Net.LateNews };

    [Theory, MemberData(nameof(All))]
    public void One_behind_another(string net, double fps, int part) => Kept(Cases.Follow(all: false).Where((_, i) => i % 7 == part), net, fps);

    [Theory, MemberData(nameof(All))]
    public void Lines_of_three_to_five(string net, double fps, int part) => Kept(Cases.Lines().Where((_, i) => i % 23 == part), net, fps);

    [Theory, MemberData(nameof(All))]
    public void Lines_with_seconds_between_the_ships(string net, double fps, int part) => Kept(Cases.Spaced().Where((_, i) => i % 53 == part), net, fps);

    [Theory, MemberData(nameof(All))]
    public void Everything_out_of_the_ordinary(string net, double fps, int part) => Kept(Cases.Odd().Where((_, i) => i % 3 == part % 3), net, fps);

    [Fact]
    public void Seen_from_behind_the_ship() => Kept(Cases.Follow(all: false).Concat(Cases.Odd()).Where((_, i) => i % 9 == 0), "here", 60, behind: true);

    [Fact]
    public void With_a_server_that_puts_ships_out_before_the_ring_or_through_its_middle_or_starts_them_at_their_real_gap() =>
        Kept(new[] { Server.InFront, Server.Middle, Server.RealGap }.SelectMany(s => Cases.Follow(s, false)).Where((_, i) => i % 13 == 0), "50 ms", 60);

    [Fact]
    public void With_a_server_that_takes_far_ships_out_of_a_players_game_all_is_as_it_was()
    {
        foreach ((string name, Func<Crossing> world) in Cases.Follow(all: false).Concat(Cases.Lines()).Where((_, i) => i % 97 == 0))
            foreach ((Result now, Result before) in Cases.Run("", name, world, Net.Streams, 60).Zip(Cases.Run("", name, world, Net.Streams, 60, fly: false)))
                Assert.Equal((0, before.Judge.Blinks, before.Judge.Clears), (now.Judge.CarriedFor, now.Judge.Blinks, now.Judge.Clears));
    }

    /// <summary>The exit stands open by then, so each trip is as long as the way: a picture that took it for shorter stood waiting behind the exit for two seconds.</summary>
    [Fact]
    public void One_that_goes_in_long_after_the_first_is_out_comes_out_when_its_own_trip_is_over()
    {
        (string name, Func<Crossing> world) = Cases.Spaced().First(c => c.Name == "4 ships 5 s apart, 150 m/s, ship 6 s, all fly on");
        List<Result> seen = Cases.Run("", name, world, Net.Here, 60, masked: true).ToList();
        Assert.NotEmpty(seen);
        Assert.All(seen, r => Assert.True(r.Judge.Stands.Value < 0.3 && r.Judge.Slowest.Value > 4, $"{r.Who}: stands {r.Judge.Stands.Value}, slowest {r.Judge.Slowest.Value}"));
    }

    [Fact]
    public void A_player_who_has_stopped_behind_the_exit_sees_the_next_ones_where_they_are()
    {
        // (The game doesn't tell again of a ship that stands: its time stays an old one. All who came after it were drawn a quarter of a second behind for as long as they flew.)
        Crossing world = Cases.Spaced().First(c => c.Name == "3 ships 7 s apart, 150 m/s, gate 20 s, each stops behind the exit").World();
        var scene = new Scene(world, Net.Here, 60, 5);
        Traveller stands = world.Ships[0], comes = world.Ships[2];
        scene.Watch(stands);
        double off = 0;
        int seen = 0;
        scene.Each = (c, now) =>
        {
            if (!(now > comes.OutAt + 3) || comes.Speed < 100 || stands.Speed > 0)
                return;
            (off, seen) = (Math.Max(off, c.Of(comes).Off), seen + 1);
        };
        scene.Run();
        Assert.True(seen > 60);
        Assert.InRange(off, 0, 0.1);
    }

    [Fact]
    public void The_judge_sees_what_is_wrong_today()
    {
        List<Result> today = Cases.Run("", "", Cases.Follow(all: false).First().World, Net.Here, 60, fly: false).ToList();
        Assert.Contains(today, r => r.Judge.Blinks > 0);
        // And that the sky laid over the exit's hole for a moment must leave the ships out.
        Assert.Contains(Cases.Follow(all: false).Take(8).SelectMany(c => Cases.Run("", c.Name, c.World, Net.Here, 60, sky: false)), r => r.Judge.Blinks > 0);
    }

    private static void Kept(IEnumerable<(string Name, Func<Crossing> World)> cases, string net, double fps, bool behind = false)
    {
        int seen = 0, flown = 0;
        var broken = new List<string>();
        foreach ((string name, Func<Crossing> world) in cases)
            foreach (Result r in Cases.Run("", name, world, Nets[net], fps, behind: behind))
            {
                if (r.Judge.Other.Stranger == null)
                    (seen, flown) = (seen + 1, flown + (r.Judge.CarriedFor > 0 ? 1 : 0));
                broken.AddRange(r.Judge.Broken().Select(b => $"{r.Who} {b} -- {name}"));
                broken.AddRange(r.Scene.Pairs.Where(p => p.Broken).Select(p => $"{p.Who} are in one another: {p.Gap} -- {name}"));
            }
        Assert.True(broken.Count == 0, string.Join("\n", broken.Distinct().Take(10)));
        Assert.True(flown > 0.8 * seen, $"{flown} of {seen} flew");
    }
}
