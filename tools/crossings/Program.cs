using System.Diagnostics;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;
using WormholeDrive.Tests;

string what = args.Length > 0 ? args[0] : "all";
var clock = Stopwatch.StartNew();
switch (what)
{
    case "one":
        One(args[1], args.Contains("today"), args.Contains("far") ? Net.Far : args.Contains("near") ? Net.Near : args.Contains("stiff") ? Net.Stiff : args.Contains("late") ? Net.LateNews : args.Contains("never") ? Net.NoNews : args.Contains("streams") ? Net.Streams : Net.Here, args.Contains("30") ? 30 : 60, args.Skip(2).FirstOrDefault(a => a.StartsWith("eye="))?[4..], args.Skip(2).FirstOrDefault(a => a.StartsWith("from="))?[5..]);
        break;
    case "csv":
        Csv(args[1], args.Contains("today"), args.Skip(2).First(a => a.StartsWith("eye="))[4..]);
        return 0;
    default:
        return All(args);
}
Console.WriteLine($"({clock.Elapsed.TotalSeconds:0.0} s)");
return 0;

static IEnumerable<(string Group, string Name, Func<Crossing> World)> Everything() =>
    Cases.Follow().Select(c => ("follow", c.Name, c.World)).Concat(Cases.Lines().Select(c => ("line", c.Name, c.World))).Concat(Cases.Odd().Select(c => ("odd", c.Name, c.World)))
        .Concat(Cases.Spaced().Select(c => ("spaced", c.Name, c.World)))
        .Concat(Cases.Follow(Server.RealGap, false).Select(c => ("real gap", "real gap: " + c.Name, c.World))).Concat(Cases.Follow(Server.InFront, false).Select(c => ("in front", "in front: " + c.Name, c.World)))
        .Concat(Cases.Follow(Server.Middle, false).Concat(Cases.Lines(Server.Middle)).Select(c => ("middle", "through the middle: " + c.Name, c.World)));

static void One(string part, bool today, Net net, double fps, string? eye, string? from)
{
    (string group, string name, Func<Crossing> make) = Everything().First(c => c.Name.Contains(part));
    Crossing world = make();
    var scene = new Scene(world, net, fps, 5);
    foreach (Traveller s in world.Ships.Where(s => s.StopsAt == null && s.Stranger == null)) scene.Watch(s, fly: !today);
    double told = 0, start = from == null ? 0 : double.Parse(from);
    var before = new Dictionary<Traveller, (double T, double Z)>();
    Traveller me = eye == null ? world.Ships[^1] : world.Ships.First(s => s.Name == eye);
    scene.Each = (c, now) =>
    {
        if (c.Me != me || now < told) return;
        if (from != null)
        {
            foreach (Traveller o in world.Ships.Where(o => o != me))
            {
                Look l = c.Of(o);
                (double t0, double z0) = before.GetValueOrDefault(o, (now - 1, l.At.Z));
                if (now >= start && now < start + 0.4 || now >= start && (int)(now * 4) != (int)((now - 0.017) * 4))
                    Console.WriteLine($"{now,8:0.000} {c.Leg,-6} at {world.LineOf(c.Me).Along(c.Seen?.Self.At ?? default),9:0.00} own {Vector3D.Dot(c.Seen?.Self.Speed ?? default, world.LineOf(c.Me).Axis),7:0.00} m/s | {o.Name} {o.Where,-8} {(l.Carried ? "pict" : "true")} {l.At.Z,9:0.000} m, {(l.At.Z - z0) / (now - t0),8:0.00} m/s, rule {c.Fly.Ship(o)?.Along.At,9:0.000} {c.Fly.Ship(o)?.Along.Speed,8:0.00} | bound {c.Fly.Ship(o)?.Bound.At,8:0.00} in {c.Fly.Ship(o)?.Bound.In,6:0.00} | side {l.At.X,6:0.00} {l.At.Y,6:0.00} off {l.Off,7:0.00} {100 * l.Share,4:0}% {l.How}");
                before[o] = (now, l.At.Z);
            }
            return;
        }
        told = now + 0.2;
        if (world.Ships.All(s => s.Where == Stretch.Entrance)) return;
        Console.WriteLine($"{now,7:0.00} {c.Leg,-6} at {world.LineOf(c.Me).Along(c.Seen?.Self.At ?? default),7:0} | " + string.Join(" | ", world.Ships.Where(o => o != me).Select(o => { Look l = c.Of(o); return $"{o.Name} {o.Where,-8} {(l.Carried ? "pict" : "true")} {l.At.Z,7:0.0} m ({l.At.X,5:0.0} {l.At.Y,5:0.0}) off {l.Off,6:0.0} {100 * l.Share,4:0}% {l.How}"; })));
    };
    scene.Run();
    Console.WriteLine($"{group}: {name}");
    foreach (Client c in scene.Clients.Where(c => c.Me == me)) foreach (string s in c.Log) Console.WriteLine(s);
    foreach (Judge j in scene.Judges.Where(j => j.Client.Me == me))
        Console.WriteLine($"{j.Client.Me.Name} sees {j.Other.Name}: jump {j.Jump}\n   change {j.Change}\n   push {j.Push}\n   gap {j.Gap}\n   gone {j.Gone}, blinks {j.Blinks} {j.FirstBlink}, pops {j.PopUps} {j.FirstPopUp}\n   slowest {j.Slowest}\n   wall {j.Wall}\n   reach {j.Reach}, touch {j.Touch}\n   at let-out {j.AtLetOut:0.0}, carried {j.CarriedFor:0.0} s, fastest {j.FastestIn}");
}

// For the charts (charts/draw.py): one player's view of all the others, frame by frame. Time 0: the first ship's nose is at the opening. Metres ahead of the player's own ship's middle.
static void Csv(string part, bool today, string eye)
{
    (_, string name, Func<Crossing> make) = Everything().First(c => c.Name.Contains(part));
    Crossing world = make();
    var scene = new Scene(world, Net.Near, 60, 5);
    foreach (Traveller s in world.Ships.Where(s => s.StopsAt == null && s.Stranger == null)) scene.Watch(s, fly: !today);
    Traveller me = world.Ships.First(s => s.Name == eye);
    List<Traveller> others = world.Ships.Where(o => o != me && o.Stranger == null).ToList();
    var rows = new List<(double Now, string Row)>();
    double lane = double.NaN;
    scene.Each = (c, now) =>
    {
        if (c.Me != me || c.Seen is not { } seen) return;
        if (c.Leg == Leg.Lane && double.IsNaN(lane)) lane = now;
        double entrance = c.Leg == Leg.Before ? -seen.Entrance.Along(seen.Self.At) : c.Leg == Leg.Lane ? me.Flight!.Entrance(now - lane) : double.NaN, exit = c.Leg == Leg.Lane ? me.Flight!.Exit(now - lane) : c.Leg == Leg.After ? -world.Exit.Along(seen.Self.At) : double.NaN;
        rows.Add((now, FormattableString.Invariant($"{c.Leg},{entrance:0.00},{exit:0.00}") + string.Concat(others.Select(o => { Look l = c.Of(o); return FormattableString.Invariant($",{(l.There ? l.At.Z : double.NaN):0.00},{l.Share:0.000},{(l.Carried ? 1 : 0)}"); }))));
    };
    scene.Run();
    Console.WriteLine($"# {name}; {me.Name} looks; half {me.Hull.HalfLength}; others " + string.Join(" ", others.Select(o => $"{o.Name}:{o.Hull.HalfLength}")));
    Console.WriteLine("t,leg,entrance,exit" + string.Concat(others.Select(o => $",{o.Name},{o.Name}_seen,{o.Name}_drawn_elsewhere")));
    foreach ((double now, string row) in rows)
        Console.WriteLine(FormattableString.Invariant($"{now - scene.Zero:0.000},") + row);
}

static int All(string[] args)
{
    bool today = args.Contains("today"), brief = args.Contains("brief");
    Net[] nets = args.Contains("nets") ? [Net.Here, Net.Near, Net.Far, Net.Stiff] : args.Contains("news") ? [Net.LateNews, Net.NoNews] : args.Contains("streams") ? [Net.Streams] : [Net.Here];
    string? only = args.FirstOrDefault(a => a.StartsWith("only="))?[5..];
    bool table = args.Contains("table"); // every pair on a line of its own, to sort and count elsewhere
    if (table)
        Console.WriteLine("group;net;fps;who;case;flown;jump;push;gap;blinks;gone;pops;at_once;slowest;stands;wall;touch;let_out;reach_s;early_s;deep_s;back_s;first_blink;first_pop");
    else
        Console.WriteLine($"{"",-42}{"pairs",6}{"flown",6}{"jump m",8}{"push",7}{"gap m",7}{"others",7}{"blinks",7}{"gone s",7}{"pops",6}{"at once",8}{"slowest",8}{"stands",7}{"wall m",8}{"touch",7}{"let out",8}{"reach s",8}{"early s",8}{"deep s",8}{"back s",8}");
    // (One group after another: all of them at once would fill the memory.)
    int broken = 0;
    foreach (string kind in only != null ? [only] : Everything().Select(c => c.Group).Distinct().ToList())
        broken += Group(kind, nets, today, brief, table, args);
    if (table)
        return 0;
    Console.WriteLine(broken == 0 ? "ALL LIMITS KEPT" : $"FAILED: {broken} limits broken");
    return broken == 0 || today ? 0 : 1;
}

/// <summary>Runs one group of cases and says how they went.</summary>
/// <returns>How many limits were broken.</returns>
static int Group(string kind, Net[] nets, bool today, bool brief, bool table, string[] args)
{
    var jobs = (from c in Everything() where c.Group == kind from net in nets from fps in new[] { 60.0, 30 } select (c, net, fps)).ToList();
    var all = new List<Result>[jobs.Count];
    Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => all[i] = Cases.Run(jobs[i].c.Group, jobs[i].c.Name, jobs[i].c.World, jobs[i].net, jobs[i].fps, !today, !args.Contains("sky"), args.Contains("behind"), args.Contains("masked")).ToList());
    if (table)
    {
        foreach (Result r in all.SelectMany(r => r))
            Console.WriteLine(FormattableString.Invariant($"{r.Group};{r.Net.Name};{r.Fps};{r.Who};{r.Case};{r.Judge.CarriedFor:0.0};{r.Judge.Jump.Value:0.000};{r.Judge.Push.Value:0.0};{r.Judge.Gap.Value:0.0};{r.Judge.Blinks};{r.Judge.Gone.Value:0.00};{r.Judge.PopUps};{r.Judge.AtOnce};{r.Judge.Slowest.Value:0.0};{r.Judge.Stands.Value:0.00};{r.Judge.Wall.Value:0.0};{r.Judge.Touch.Value:0.000};{r.Judge.AtLetOut:0.0};{r.Judge.ReachFor:0.00};{r.Judge.ReachEarly:0.00};{r.Judge.TooDeep:0.00};{r.Judge.BackIn.Value:0.00};{r.Judge.FirstBlink};{r.Judge.FirstPopUp}"));
        return 0;
    }
    int broken = 0;
    foreach (var set in all.SelectMany(r => r).GroupBy(r => (r.Group, r.Net.Name, r.Fps)))
    {
        List<Result> rs = set.ToList();
        List<(Between Pair, string Case)> pairs = rs.GroupBy(r => r.Scene).SelectMany(s => s.Key.Pairs.Select(p => (p, s.First().Case))).ToList();
        double Most(Func<Judge, double> of) => rs.Max(r => double.IsNaN(of(r.Judge)) ? double.NegativeInfinity : of(r.Judge));
        Console.WriteLine($"{set.Key.Group + ", " + set.Key.Name + ", " + set.Key.Fps,-42}{rs.Count,6}{rs.Count(r => r.Judge.CarriedFor > 0),6}{Most(j => j.Jump.Value),8:0.00}{Most(j => j.Push.Value),7:0}{-Most(j => -j.Gap.Value),7:0.0}"
            + $"{(pairs.Count > 0 ? pairs.Min(p => p.Pair.Gap.Value) : double.NaN),7:0.0}{rs.Count(r => r.Judge.Blinks > 0),7}{Most(j => j.Gone.Value),7:0.0}{rs.Count(r => r.Judge.PopUps > 0),6}{rs.Count(r => r.Judge.AtOnce > 0),8}{-Most(j => -j.Slowest.Value),8:0.0}{Most(j => j.Stands.Value),7:0.00}{-Most(j => j.Wall.Value),8:0.0}{Most(j => j.Touch.Value),7:0.00}{Most(j => j.AtLetOut),8:0.0}{Most(j => j.ReachFor),8:0.0}{Most(j => j.ReachEarly),8:0.0}{Most(j => j.TooDeep),8:0.00}{Most(j => j.BackIn.Value),8:0.00}");
        List<string> bad = rs.SelectMany(r => r.Judge.Broken().Select(b => $"{r.Who} {b} -- {r.Case}")).Concat(pairs.Where(p => p.Pair.Broken).Select(p => $"{p.Pair.Who} are in each other: {p.Pair.Gap} -- {p.Case}")).ToList();
        broken += bad.Count;
        foreach (string b in bad.Take(today ? 0 : brief ? 2 : 6))
            Console.WriteLine("    BROKEN " + b);
        if (bad.Count > 0)
            Console.WriteLine($"    {bad.Count} limits broken, in {rs.Count(r => r.Judge.Broken().Any())} of {rs.Count} pairs");
        if (rs.Count(r => r.Judge.Excused().Any()) is > 0 and int excused)
            Console.WriteLine($"    not counted: {excused} of {rs.Count} pairs would break a limit this server can't keep (Judge.Excused)");
        if (args.Contains("worst"))
        {
            Top("jump m", j => j.Jump.Value, j => j.Jump.Where);
            Top("push m/s2", j => j.Push.Value, j => j.Push.Where);
            Top("gap m", j => -j.Gap.Value, j => j.Gap.Where);
            Top("slowest", j => -j.Slowest.Value, j => j.Slowest.Where);
            Top("stands s", j => j.Stands.Value, j => j.Stands.Where);
            Top("reach m", j => j.Reach.Value, j => j.Reach.Where);
            Top("early s", j => j.ReachEarly, j => j.Reach.Where);
            Top("deep s", j => j.TooDeep, j => "");
            Top("back s", j => j.BackIn.Value, j => j.BackIn.Where);
            Top("let out m", j => double.IsNaN(j.AtLetOut) ? -1 : j.AtLetOut, j => "");
        }

        void Top(string name, Func<Judge, double> of, Func<Judge, string> where) =>
            Console.WriteLine($"  {name,-10} " + string.Join("\n             ", rs.OrderByDescending(r => of(r.Judge)).Take(2).Select(r => $"{of(r.Judge),8:0.00}  {r.Who}: {r.Case} [{where(r.Judge)}]")));
    }
    return broken;
}
