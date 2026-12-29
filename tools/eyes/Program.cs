using System.Collections.Concurrent;
using System.Globalization;
using Eyes;
using WormholeDrive.Rules;

bool middle = args.Contains("middle"); // with a server from before 0.9.6: all come out through the middle
string Arg(string name, string other) => args.FirstOrDefault(a => a.StartsWith(name + "="))?[(name.Length + 1)..] ?? other;
switch (args.FirstOrDefault() ?? "all")
{
    case "one": One(Arg("family", "base"), int.Parse(Arg("n", "0")), !args.Contains("today")); break;
    case "trace": Trace(Arg("family", "base"), int.Parse(Arg("n", "0")), Arg("eye", "B"), Arg("of", "A"), double.Parse(Arg("from", "0")), double.Parse(Arg("to", "999")), double.Parse(Arg("step", "0.1")), !args.Contains("today")); break;
    default: All(int.Parse(Arg("count", "100")), Arg("family", ""), int.Parse(Arg("start", "0"))); break;
}

void One(string family, int n, bool fly)
{
    Play p = new Play(Cases.Make(family, n, middle), fly).Run();
    Console.WriteLine(p.Case.Told + (p.Touched ? $"  [SHIPS IN EACH OTHER IN TRUTH from {p.TouchedAt:0.0}]" : ""));
    foreach ((Game g, Watcher w) in p.Pairs)
        foreach ((string kind, Fault f) in w.Faults)
            Console.WriteLine($"{g.Me.Name} of {w.Other.Name}: {kind,-16} {f.Times,4} x, worst {f.Worst,7:0.0}  {f.When}");
    foreach ((string kind, Fault f) in p.Both) Console.WriteLine($"{kind} {f.Times} x, worst {f.Worst:0.0} {f.When}");
    foreach (Game g in p.Games) foreach (string s in g.Log) Console.WriteLine("  " + s);
}

void Trace(string family, int n, string eye, string of, double from, double to, double step, bool fly)
{
    var p = new Play(Cases.Make(family, n, middle), fly);
    double next = from;
    p.Each = (g, now) =>
    {
        if (g.Me.Name != eye || now < next || now > to) return;
        next = now + step;
        Watcher w = p.Pairs.First(q => q.Game == g && q.Watcher.Other.Name == of).Watcher;
        FlownShip? s = g.Fly.Ship(w.Other);
        Console.WriteLine(FormattableString.Invariant($"{now:0.000};{g.Leg};{w.Other.Stage};{(w.Carried ? 1 : 0)};{w.Rel.X:0.00};{w.Rel.Y:0.00};{w.Rel.Z:0.00};{w.TrueZ:0.00};{w.Sight:0.00};{s?.Along.Speed:0.0};{s?.Bound.At:0};{s?.Bound.In:0.0};{g.EntranceZ:0};{g.ExitZ:0};{(g.EyesIn ? 1 : 0)};{g.Self:0.0};{w.TurnedBy:0}"));
    };
    Console.WriteLine("t;leg;stage;carried;x;y;ahead;truly;sight;speed;bound;in;entrance;exit;eyes_in;self;turned");
    p.Run();
}

void All(int count, string only, int start)
{
    foreach (string family in Cases.Families.Where(f => only == "" || only.Split(',').Contains(f)))
    {
        var found = new ConcurrentBag<(string Kind, bool Fly, double Worst, int Number, string Who, string When, double Seconds)>();
        var changes = new ConcurrentBag<(string Kind, string Why, bool Fly, double Off, double Mist, double Px, int Number, string Who, double At)>();
        int pairs = 0, carried = 0, failed = 0, touched = 0;
        Parallel.For(start, start + count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, n =>
        {
            foreach (bool fly in new[] { true, false })
            {
                Play p;
                try { p = new Play(Cases.Make(family, n, middle), fly).Run(); }
                catch (Exception ex) { Interlocked.Increment(ref failed); found.Add(("THREW", fly, 1, n, "", ex.ToString().Split('\n')[0] + ex.StackTrace?.Split('\n')[0], 0)); continue; }
                if (p.Touched) { Interlocked.Increment(ref touched); break; }
                foreach ((Game g, Watcher w) in p.Pairs)
                {
                    if (fly) { Interlocked.Increment(ref pairs); if (w.Ever) Interlocked.Increment(ref carried); }
                    foreach (var c in w.Changes) changes.Add((c.Kind, c.Why, fly, c.Off, Course.Mist(p.Case.Server.R), c.Px, n, $"{g.Me.Name} of {w.Other.Name}", c.At));
                    foreach ((string kind, Fault f) in w.Faults) found.Add((kind, fly, f.Worst, n, $"{g.Me.Name} of {w.Other.Name}", f.When, f.Seconds));
                }
                foreach ((string kind, Fault f) in p.Both) found.Add((kind, fly, f.Worst, n, "", f.When, 0));
            }
        });
        Console.WriteLine($"== {family}: {count} cases, {touched} of them left out, {pairs} pairs, {carried} with a picture{(failed > 0 ? $", {failed} THREW" : "")}");
        if (args.Contains("why"))
        {
            foreach (var w in changes.Where(c => c.Off < 0.6 * c.Mist).GroupBy(c => (c.Kind, c.Why)).OrderByDescending(g => g.Count(c => c.Fly)))
            {
                var worst = w.Where(c => c.Fly).OrderByDescending(c => c.Px).FirstOrDefault();
                Console.WriteLine($"   {w.Key.Kind} {w.Key.Why,-70} {w.Where(c => c.Fly).DistinctBy(c => (c.Number, c.Who)).Count(),5} (today {w.Where(c => !c.Fly).DistinctBy(c => (c.Number, c.Who)).Count()})  biggest {worst.Px:0} px at {worst.Off:0} m: {worst.Number} {worst.Who} t={worst.At:0.00}");
            }
            continue;
        }
        if (args.Contains("list"))
        {
            foreach (var f in found.Where(f => f.Fly && f.Kind == Arg("kind", "")).OrderByDescending(f => f.Worst).Take(int.Parse(Arg("top", "20"))))
                Console.WriteLine($"   {f.Number} {f.Who} {f.Worst:0.0} {f.When}\n        {Cases.Make(family, f.Number, middle).Told}");
            continue;
        }
        foreach (var kind in found.GroupBy(f => f.Kind).OrderBy(g => g.Key))
        {
            var mine = kind.Where(f => f.Fly).OrderByDescending(f => f.Worst).ToList();
            Console.WriteLine($"  {kind.Key,-16} {mine.Count,5} (today {kind.Count(f => !f.Fly)})");
            foreach (var f in mine.Take(3)) Console.WriteLine($"      {f.Number,5} {f.Who} {f.Worst:0.0}: {f.When}");
        }
    }
}
