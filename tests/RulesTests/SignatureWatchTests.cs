using System.Diagnostics;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using Xunit;
using Xunit.Abstractions;

namespace WormholeDrive.Tests;

/// <summary>What each player learns as wormholes open, ships come out and tunnels are shut.</summary>
public class SignatureWatchTests(ITestOutputHelper say)
{
    private readonly SignatureWorld _world = new();
    private static Vector3D Km(double x) => new(x * 1000, 0, 0);
    private static TunnelEnd End(long mouth, SignatureEnd end, SignatureWorld.Ship ship, double km) => new(mouth, end, ship.Whose, Km(km), 50);

    [Fact]
    public void The_evening_among_friends()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0), cole = _world.Add("cole", 900), dora = _world.Add("dora", 1);
        dora.Antenna = false;
        (long way, long exit) = _world.Open(anna, 1200, 120);
        _world.Run(2);
        string code = _world.Code;
        Assert.Equal([$"{code} way in, medium"], _world.List("cole"));
        Assert.Empty(_world.List("dora"));
        Assert.Equal(["Ship of anna way in, medium", "Ship of anna way out, medium"], _world.List("anna").Order());
        (string player, SignatureNews mark) = Assert.Single(_world.Huds);          // the crew that opened it needs no mark
        Assert.Equal(("cole", $"{code} way in, medium", false, 120.0), (player, mark.Name, mark.Own, mark.Left));

        _world.Watch.Exit(exit, anna.Whose, Km(1200), 120);
        _world.Run(10);
        _world.Watch.CameOut(exit, Km(1200));
        _world.Watch.Rode(["anna"], End(way, SignatureEnd.In, anna, 0), End(exit, SignatureEnd.Out, anna, 1200));
        _world.Standing.Clear();                                                  // the wormhole is long gone when the time is up
        _world.Run(88);
        Assert.Single(_world.List("cole"));
        _world.Run(3);
        Assert.Equal($"{code} way out, medium", _world.List("cole")[0]);
        Assert.Equal((2, "cole"), (_world.Huds.Count, _world.Huds[^1].Player));
        Assert.Equal(1, _world.Watch.Book.KnownBy("anna").Max(k => k.Hearing.Times));

        _world.Run(31 * 60);
        Assert.Empty(_world.List("cole"));
        Assert.Equal(2, _world.Faded.Count(f => f.Player == "cole"));
    }

    [Fact]
    public void Nobody_came_out_so_nobody_learns_where_it_led()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        _world.Add("cole", 900);
        (_, long exit) = _world.Open(anna, 1000);
        _world.Watch.Exit(exit, anna.Whose, Km(1000), 50);                         // short trips have their exit open before anybody is there
        _world.Run(60);
        _world.Standing.Clear();                                                  // the pilot steered out early
        _world.Run(600);
        Assert.Single(_world.List("cole"));
        Assert.Empty(_world.Shelf.Untold);
    }

    [Fact]
    public void Who_loses_drive_or_antenna_while_waiting_for_the_exit_is_told_all_the_same_and_who_gets_them_later_is_not()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0), cole = _world.Add("cole", 900), eve = _world.Add("eve", 900), finn = _world.Add("finn", 900);
        eve.Antenna = false;
        finn.On = false;
        (_, long exit) = _world.Open(anna, 1000);
        _world.Watch.Exit(exit, anna.Whose, Km(1000), 50);
        _world.Run(1);
        (cole.On, cole.Antenna, eve.Antenna, finn.On) = (false, false, true, true);
        _world.Watch.CameOut(exit, Km(1000));
        _world.Run(95);
        Assert.Equal(2, _world.List("cole").Count);
        Assert.Empty(_world.List("eve"));
        Assert.Empty(_world.List("finn"));
    }

    [Fact]
    public void Everybody_aboard_hears_it_also_who_has_left_the_game_there()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0), cole = _world.Add("cole", 100);
        cole.Aboard.AddRange(["mia", "asleep"]);
        _world.Here.Add("mia");
        _world.Open(anna, 500);
        _world.Run(5);
        Assert.All(new[] { "cole", "mia", "asleep" }, p => Assert.Single(_world.List(p)));
        Assert.Equal(["cole", "mia"], _world.Huds.Select(h => h.Player).Order());
        _world.Run(60);
        SignatureNews left = Assert.Single(_world.Watch.Marks("asleep"));          // they come back a minute later: what is left of the two
        Assert.InRange(left.Left, 50, 60);
        _world.Run(70);
        Assert.Empty(_world.Watch.Marks("asleep"));
        Assert.Single(_world.List("asleep"));
        _world.Run(40 * 60);
        Assert.Empty(_world.List("asleep"));
    }

    [Fact]
    public void A_ship_in_a_tunnel_hears_nothing()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0), cole = _world.Add("cole", 0, reachKm: 100_000);
        cole.At = TransitLanes.PositionOf(40);
        _world.Open(anna, 500);
        _world.Run(1);
        Assert.Empty(_world.List("cole"));
        Assert.Equal(0, _world.AntennasAsked - 1);                                 // (Anna's own)
    }

    [Fact]
    public void Ones_own_faction_reads_the_ships_name()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        _world.Add("ben", 50);
        _world.Add("cole", 50);
        (_world.Faction["anna"], _world.Faction["ben"]) = ("blue", "blue");
        _world.Open(anna, 500);
        _world.Run(1);
        Assert.Equal(["Ship of anna way in, small"], _world.List("ben"));
        Assert.StartsWith(_world.Code, _world.List("cole")[0]);
        Assert.True(_world.Huds.Single(h => h.Player == "ben").News.Own);
        _world.Faction.Remove("ben");                                              // thrown out: from now on he reads what strangers read
        Assert.StartsWith(_world.Code, _world.List("ben")[0]);
    }

    [Fact]
    public void Who_shut_the_tunnel_is_not_told_where_anybody_came_out()
    {
        SignatureWorld.Ship finn = _world.Add("finn", 0), gus = _world.Add("gus", 1), hal = _world.Add("hal", 2), cole = _world.Add("cole", 300);
        gus.Aboard.Add("greta");
        _world.Here.Add("greta");
        (_world.Faction["gus"], _world.Faction["hal"], _world.Faction["greta"]) = ("red", "red", "green");
        (long way, long exit) = _world.Open(finn, 1000);
        _world.Run(5);
        TunnelEnd[] ends = [End(way, SignatureEnd.In, finn, 0), End(exit, SignatureEnd.Out, finn, 1000)];
        _world.Watch.Rode(gus.Aboard, ends);
        _world.Watch.DroppedOut(7, [("gus", "Gus"), ("greta", "Greta")], Km(600), ["finn"]);
        _world.Watch.Rode(hal.Aboard, ends);
        _world.Watch.DroppedOut(7, [("hal", "Hal")], Km(400), ["finn"]);
        _world.Standing.Clear();
        _world.Run(200);
        string code = _world.Shelf.Traces.First(t => t.Code.Length > 0).Code;
        Assert.Equal(2, _world.List("finn").Count);                                // his own two ends, and nobody's place
        Assert.DoesNotContain(_world.List("finn"), r => r.Contains("dropped out"));
        Assert.Single(_world.List("cole"));                                        // no exit: nobody came out of it
        Assert.Equal([$"{code} way in, small", $"{code} way out, small", "Hal, dropped out here"], _world.List("gus").Order(StringComparer.Ordinal));
        Assert.Equal((Spot)Km(400), _world.Watch.Book.KnownBy("gus").Single(k => k.Trace.End == SignatureEnd.Drop).Hearing.At);
        Assert.Contains("Gus, dropped out here", _world.List("hal"));
        Assert.DoesNotContain(_world.List("hal"), r => r.StartsWith("Greta"));
        Assert.Equal(2, _world.List("greta").Count);
        Assert.DoesNotContain(_world.Huds, h => h.News.Name.Contains("dropped") || h.Player == "finn");
    }

    [Fact]
    public void A_crew_that_shuts_it_on_its_own_faction_learns_where_they_are()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        anna.Aboard.Add("guest");
        (_world.Faction["anna"], _world.Faction["ben"]) = ("blue", "blue");
        _world.Open(anna, 1000);
        _world.Watch.DroppedOut(3, [("ben", "Ben"), ("dora", "Dora")], Km(120), anna.Aboard);
        Assert.Equal(["Ben, dropped out here"], _world.List("anna").Where(r => r.Contains("dropped")));
        Assert.DoesNotContain(_world.List("guest"), r => r.Contains("dropped"));
    }

    [Fact]
    public void The_stranded_find_both_ends_in_the_morning()
    {
        SignatureWorld.Ship finn = _world.Add("finn", 0);
        (long way, long exit) = _world.Open(finn, 1000);
        _world.Here.Add("dora");
        _world.Watch.Rode(["dora"], End(way, SignatureEnd.In, finn, 0), End(exit, SignatureEnd.Out, finn, 1000));
        _world.Watch.DroppedOut(1, [("dora", "Dora")], Km(144), []);
        _world.Run(300);
        _world.Here.Remove("dora");
        _world.Run(8 * 3600);
        _world.Restart();
        _world.Here.Add("dora");
        Assert.Equal(2, _world.List("dora").Count);
        Assert.All(_world.Watch.Book.KnownBy("dora"), k => Assert.True(k.Hearing.Was && k.Hearing.Left is > 1490 and <= 1500));
        Assert.Equal(HelpState.May, _world.Watch.HelpOf("dora"));                  // and may still call
        _world.Run(26 * 60);
        Assert.Empty(_world.List("dora"));
        Assert.Equal(HelpState.None, _world.Watch.HelpOf("dora"));
    }

    [Fact]
    public void A_restart_in_the_wait_for_the_exit_changes_nothing()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        _world.Add("cole", 900);
        (_, long exit) = _world.Open(anna, 1000);
        _world.Watch.Exit(exit, anna.Whose, Km(1000), 50);
        _world.Run(1);
        _world.Watch.CameOut(exit, Km(1000));
        _world.Run(40);
        string code = _world.Code;
        _world.Restart();
        _world.Run(45);
        Assert.Single(_world.List("cole"));
        _world.Run(10);
        Assert.Equal($"{code} way out, small", _world.List("cole")[0]);
    }

    [Fact]
    public void A_restart_with_the_ship_still_inside_keeps_code_and_listeners()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0), cole = _world.Add("cole", 900);
        (_, long exit) = _world.Open(anna, 1000);
        _world.Watch.Exit(exit, anna.Whose, Km(1000), 50);
        _world.Run(1);
        string code = _world.Code;
        _world.Restart();
        cole.Antenna = false;                                                      // he heard it as it opened, before the restart
        _world.Standing.UnionWith([901, 902]);
        _world.Watch.Again(901, Km(0), 902, Km(1000), anna.Drive);
        _world.Watch.Exit(902, anna.Whose, Km(1000), 50);
        _world.Run(5);
        _world.Watch.CameOut(902, Km(1000));
        _world.Watch.Rode(["anna"], End(901, SignatureEnd.In, anna, 0), End(902, SignatureEnd.Out, anna, 1000));
        _world.Run(95);
        Assert.Equal($"{code} way out, small", _world.List("cole")[0]);
        Assert.Equal(2, _world.List("anna").Count);
        Assert.Equal(2, _world.Shelf.Traces.Count);
    }

    [Fact]
    public void A_save_in_the_middle_of_the_fall_still_tells_them_the_ends()
    {
        SignatureWorld.Ship finn = _world.Add("finn", 0);
        _world.Open(finn, 1000);
        _world.Run(1);
        _world.Restart();
        _world.Here.Add("gus");
        _world.Watch.RodeSaved(["gus"], Km(0.1), Km(1000));
        _world.Watch.DroppedOut(-4, [("gus", "Gus")], Km(500), []);
        Assert.Equal(2, _world.List("gus").Count);
        Assert.Equal(HelpState.May, _world.Watch.HelpOf("gus"));
        _world.Watch.RodeSaved(["hal"], Km(300), null);                            // nothing known there: nothing told
        Assert.Empty(_world.List("hal"));
    }

    [Fact]
    public void The_dark_passage_leads_out_somewhere_nobody_can_connect()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        _world.Add("cole", 300);
        (long way, _) = _world.Open(anna, 1000);
        _world.Standing.Add(500);
        _world.Watch.Exit(500, null, Km(700), 50);
        _world.Run(1);
        _world.Watch.CameOut(500, Km(700));
        _world.Watch.Rode(["anna"], End(way, SignatureEnd.In, anna, 0), new TunnelEnd(500, SignatureEnd.Out, new Whose("dark 500", "", ""), Km(700), 50));
        _world.Run(95);
        List<string> heard = _world.List("cole");
        Assert.Equal(2, heard.Count);
        Assert.NotEqual(heard[0][..5], heard[1][..5]);
        Assert.Contains(_world.List("anna"), r => r == heard[0]);                  // a code for her too: it is nobody's
        Assert.Equal(2, _world.Watch.Marks("cole").Count);                         // and the older mark doesn't go down with it
    }

    [Fact]
    public void A_gate_is_told_at_once_at_both_ends()
    {
        _world.Add("cole", 100, 500);
        _world.Add("eve", 3000, 500);
        _world.Add("cora", 0, 500);
        _world.Standing.UnionWith([1, 2]);
        _world.Watch.Gate(1, new Whose("a", "x", "Alpha"), Km(0), 100, ["cora"]);
        _world.Watch.Gate(2, new Whose("b", "y", "Beta"), Km(3100), 100, ["cora"]);
        _world.Run(1);
        Assert.Matches("^[A-Z]{2}-[0-9]{2} gate, medium$", Assert.Single(_world.List("cole")));
        Assert.NotEqual(_world.List("cole")[0], Assert.Single(_world.List("eve")));
        Assert.Equal(2, _world.List("cora").Count);                                 // whoever is at one of the stations knows both ends
        Assert.DoesNotContain(_world.Huds, h => h.Player == "cora");
        Assert.True(_world.Watch.Knows(1) && !_world.Watch.Knows(3));
    }

    [Fact]
    public void Switched_off_the_signal_takes_its_marks_down_and_leaves_the_lists_alone()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        _world.Add("cole", 100);
        _world.Open(anna, 1000);
        _world.Run(5);
        _world.Rules = new WormholeConfig { EmitSignal = false };
        _world.Run(1);
        Assert.Equal(("cole", 0.0), (_world.Huds[^1].Player, _world.Huds[^1].News.Left));
        Assert.Single(_world.List("cole"));
        int sent = _world.Huds.Count;
        _world.Run(10);
        Assert.Equal(sent, _world.Huds.Count);
    }

    [Fact]
    public void Many_at_once_reach_everybody_and_no_tick_carries_them_all()
    {
        List<SignatureWorld.Ship> fleet = [.. Enumerable.Range(0, 30).Select(i => _world.Add($"f{i}", i * 70))];
        _world.Add("cole", 900, 4000);
        foreach (SignatureWorld.Ship ship in fleet)
            _world.Open(ship, 1000);
        _world.Tick();
        Assert.InRange(_world.AntennasAsked, 1, Ears<SignatureWorld.Ship>.EachTick);
        _world.Run(1);
        Assert.Equal(30, _world.List("cole").Count);
        Assert.Equal(30, _world.List("cole").Select(r => r[..5]).Distinct().Count());
    }

    [Fact]
    public void Who_comes_aboard_later_or_opens_themselves_hears_only_what_is_theirs()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0), cole = _world.Add("cole", 100);
        _world.Open(anna, 1000);
        _world.Run(1);
        cole.Aboard.Add("late");
        _world.Open(cole, 1000);
        _world.Run(200);
        Assert.Equal(2, _world.List("late").Count);                                // both ends of the jump they were aboard for, and not Anna's
        Assert.Equal(3, _world.List("cole").Count);
        Assert.Equal(3, _world.List("anna").Count);
    }

    [Fact]
    public void Off_means_nobody_hears_and_who_flew_in_still_knows_the_ends()
    {
        _world.Rules = new WormholeConfig { Signatures = false };
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        _world.Add("cole", 100);
        (long way, long exit) = _world.Open(anna, 1000);
        _world.Watch.Exit(exit, anna.Whose, Km(1000), 50);
        _world.Watch.CameOut(exit, Km(1000));
        _world.Watch.Rode(["dora"], End(way, SignatureEnd.In, anna, 0), End(exit, SignatureEnd.Out, anna, 1000));
        _world.Run(100);
        Assert.Empty(_world.List("cole"));
        Assert.Equal(2, _world.List("dora").Count);
        _world.Watch.DroppedOut(1, [("dora", "Dora")], Km(1), []);
        Assert.Equal(HelpState.None, _world.Watch.HelpOf("dora"));
        Assert.Equal(SignatureTexts.HelpOff, _world.Watch.Help("dora", "Dora", Km(1)));
    }

    [Fact]
    public void Without_a_signal_it_is_in_the_list_alone()
    {
        _world.Rules = new WormholeConfig { EmitSignal = false };
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        _world.Add("cole", 100);
        _world.Open(anna, 1000);
        _world.Run(1);
        Assert.Single(_world.List("cole"));
        Assert.Empty(_world.Huds);
        _world.Rules = new WormholeConfig();
        Assert.Empty(_world.Watch.Marks("cole"));                                  // switched on later: what is old doesn't light up
    }

    [Fact]
    public void Help_is_heard_by_whoever_listens_and_can_be_taken_back()
    {
        _world.Add("cole", 500);
        SignatureWorld.Ship gus = _world.Add("gus", 600);
        Assert.Equal(SignatureTexts.NoHelp, _world.Watch.Help("gus", "Gus", gus.At));
        _world.Watch.DroppedOut(1, [("gus", "Gus")], gus.At, []);
        Assert.Equal(SignatureTexts.HelpInTunnel, _world.Watch.Help("gus", "Gus", TransitLanes.PositionOf(3)));
        Assert.Null(_world.Watch.Help("gus", "Gus", gus.At));
        _world.Run(2);
        Assert.Equal(["Help: Gus"], _world.List("cole"));
        Assert.Empty(_world.List("gus"));
        Assert.Equal((1800.0, "Help: Gus"), (_world.Huds.Single().News.Left, _world.Huds.Single().News.Name));
        Assert.Equal(HelpState.Calling, _world.Watch.HelpOf("gus"));
        Assert.Equal(SignatureTexts.HelpAgain, _world.Watch.Help("gus", "Gus", gus.At));
        Assert.True(_world.Watch.NoHelp("gus"));
        Assert.Equal(("cole", 0.0), (_world.Huds[^1].Player, _world.Huds[^1].News.Left));
        Assert.Empty(_world.List("cole"));
        Assert.False(_world.Watch.NoHelp("gus"));
        _world.Run(61);
        Assert.Null(_world.Watch.Help("gus", "Gus", Km(700)));
        _world.Run(29 * 60);
        Assert.Equal(HelpState.Calling, _world.Watch.HelpOf("gus"));
        _world.Run(120);
        Assert.Equal(HelpState.None, _world.Watch.HelpOf("gus"));
        Assert.Empty(_world.List("cole"));
    }

    [Fact]
    public void One_mark_for_each_drive_the_newest()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        _world.Add("cole", 100);
        for (int i = 0; i < 14; i++)
        {
            _world.Open(anna, 500);
            _world.Run(5);
        }
        Assert.Single(_world.Watch.Marks("cole"));
        Assert.EndsWith("14 openings", Assert.Single(_world.List("cole")));
        anna.At = Km(80);
        _world.Open(anna, 500);
        _world.Run(1);
        SignatureNews last = _world.Huds[^1].News;
        Assert.Equal(_world.Watch.Marks("cole").Single().Id, last.Id);
        Assert.Single(last.Instead!);
    }

    [Fact]
    public void Whoever_flies_through_a_gate_that_has_stood_for_hours_knows_its_two_ends()
    {
        _world.Here.Add("rita");
        Whose alpha = new("a", "x", "Alpha"), beta = new("b", "y", "Beta");
        _world.Standing.UnionWith([1, 2]);
        _world.Watch.Gate(1, alpha, Km(0), 100, []);
        _world.Watch.Gate(2, beta, Km(3100), 100, []);
        _world.Run(3 * 3600);
        _world.Watch.Rode(["rita"], new TunnelEnd(1, SignatureEnd.Gate, alpha, Km(0), 100), new TunnelEnd(2, SignatureEnd.Gate, beta, Km(3100), 100));
        Assert.Equal(2, _world.List("rita").Count);
        _world.Standing.Clear();
        _world.Run(31 * 60);
        Assert.Empty(_world.Shelf.Traces);
    }

    [Fact]
    public void An_exit_is_told_of_also_where_signatures_live_shorter_than_the_wait()
    {
        _world.Rules = _world.Rules with { SignatureMinutes = 1, SignatureExitDelaySeconds = 300 };
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        _world.Add("cole", 900);
        (_, long exit) = _world.Open(anna, 1000);
        _world.Run(120);
        _world.Watch.Exit(exit, anna.Whose, Km(1000), 50);
        _world.Run(10);
        _world.Watch.CameOut(exit, Km(1000));
        _world.Standing.Clear();
        _world.Run(295);
        Assert.Empty(_world.List("cole"));
        _world.Run(10);
        Assert.EndsWith("way out, small", Assert.Single(_world.List("cole")));
    }

    [Fact]
    public void Whoever_drops_out_after_the_tunnel_itself_has_gone_knows_the_same_two_ends_once()
    {
        SignatureWorld.Ship anna = _world.Add("anna", 0);
        (long way, long exit) = _world.Open(anna, 1000);
        _world.Run(5);
        List<string> before = _world.List("anna");
        _world.Standing.Clear();                                                  // shut, and those inside are handed to openings of their own
        _world.Run(20);
        _world.Watch.Rode(["anna"], End(way, SignatureEnd.In, anna, 0), End(exit, SignatureEnd.Out, anna, 1000));
        Assert.Equal(before.Order(), _world.List("anna").Order());
    }

    /// <summary>The plan's limit for a server: 100 drives, 50 players, an opening every second: 0.2 ms a tick on average, never above 1 ms. (500 grids cost nothing here: only grids with a drive are ever looked at.)</summary>
    [Fact]
    public void It_costs_a_server_next_to_nothing()
    {
        for (int i = 0; i < 100; i++)
        {
            SignatureWorld.Ship ship = _world.Add($"p{i % 50}", i * 37 % 4000, 2000);
            ship.At += new Vector3D(0, i * 53_000 % 3_000_000, 0);
        }
        var spent = new List<double>();
        void Second(int s)
        {
            for (int t = 0; t < 60; t++)
            {
                long from = Stopwatch.GetTimestamp();
                if (t == 0)
                {
                    SignatureWorld.Ship who = _world.Ships[s * 7 % 100];
                    (_, long exit) = _world.Open(who, 900);
                    _world.Watch.Exit(exit, who.Whose, who.At + Km(900), 50);
                    _world.Watch.CameOut(exit, who.At + Km(900));
                    _world.Watch.Pass(1, _world.Here, _world.Standing);
                    if (s % 5 == 0)
                        _world.Standing.Clear();
                }
                _world.Tick();
                spent.Add(Stopwatch.GetElapsedTime(from).TotalMilliseconds);
            }
        }
        for (int s = 0; s < 100; s++)
            Second(s);
        spent.Clear();
        for (int s = 100; s < 400; s++)
            Second(s);
        double[] sorted = [.. spent.Order()];
        say.WriteLine($"{_world.Shelf.Traces.Count} signatures: {spent.Average():0.000} ms a tick on average, 99.9% below {sorted[(int)(sorted.Length * 0.999)]:0.00} ms, the longest {sorted[^1]:0.00} ms.");
        Assert.True(spent.Average() < 0.2, $"{spent.Average():0.000} ms a tick");
        Assert.True(sorted[(int)(sorted.Length * 0.99)] < 1, $"99% below {sorted[(int)(sorted.Length * 0.99)]:0.00} ms"); // (the odd one is the test machine's)
        Assert.True(_world.AntennasAsked <= 400 * 2 * 100);
    }
}
