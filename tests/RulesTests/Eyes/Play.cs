using WormholeDrive.Rules;
using Keen.VRage.Library.Mathematics;

namespace Eyes;

/// <summary>One case: a server, a line, everybody's eyes, and how long the frames are.</summary>
sealed class Case
{
    public required int Number; public required string Family; public string Told = "";
    public required Server Server; public required Line Line; public required Func<Craft, Eye> Eyes;
    public Func<Random, double> FrameTime = r => (1 + 0.3 * (2 * r.NextDouble() - 1)) / 60;
    public bool Masked;
    public (int Who, double At, int To)? Boards;
    public List<Craft> Watchers = [];
}

sealed class Play
{
    public Case Case { get; }
    public List<Game> Games { get; } = [];
    public List<(Game Game, Watcher Watcher)> Pairs { get; } = [];
    /// <summary>Two others in each other, for somebody.</summary>
    public Dictionary<string, Fault> Both { get; } = [];
    public Action<Game, double>? Each { get; set; }
    /// <summary>Two ships flew through each other in truth, which the game's own physics wouldn't let them: such a case shows nothing.</summary>
    public bool Touched; public double TouchedAt;

    public Play(Case c, bool fly)
    {
        Case = c;
        foreach (Craft me in c.Watchers)
        {
            var g = new Game(c.Server, me, c.Line, c.Eyes(me), fly, 100 + c.Number + c.Server.Ships.IndexOf(me));
            if (c.Boards is { } b && c.Server.Ships[b.Who] == me) g.Boards = (b.At, c.Server.Ships[b.To]);
            Games.Add(g);
            foreach (Craft o in c.Server.Ships.Where(o => o != me)) Pairs.Add((g, new Watcher(g, o, c.Masked)));
        }
    }

    public Play Run(double longest = 150)
    {
        Server s = Case.Server;
        var chance = new Random(Case.Number * 7 + 1);
        double end = double.PositiveInfinity, real = 0, pace = Case.Line.Pace;
        var next = Games.Select(_ => chance.NextDouble() / 60).ToArray();
        while (real < Math.Min(longest, end))
        {
            double step = Case.Line.Local ? Case.FrameTime(chance) : 1 / 60.0 / pace;
            // (A frame that hangs: the game makes its steps up one by one before it draws.)
            double todo = step * pace;
            if (Case.Line.Local) { for (int n = Math.Max(1, (int)Math.Round(todo * 60)), i = 0; i < n; i++) s.Tick(todo / n); }
            else s.Tick(1 / 60.0);
            real = s.Now / pace;
            for (int i = 0; i < s.Ships.Count && !Touched; i++)
                for (int j = i + 1; j < s.Ships.Count; j++)
                {
                    Craft a = s.Ships[i], b = s.Ships[j];
                    if (a.Stage == b.Stage && a.Stage is Stage.World or Stage.Out && b.Stage == a.Stage && Gap(new Vector3D(a.Off.X - b.Off.X, a.Off.Y - b.Off.Y, a.Z - b.Z), a, b) < 0) (Touched, TouchedAt) = (true, real);
                }
            if (double.IsInfinity(end) && s.Ships.All(x => x.Stage >= Stage.Out || x.Stage == Stage.World && x.WasTold && !x.Told && real > 40)) end = real + 9;
            foreach (Game g in Games) g.Send();
            for (int i = 0; i < Games.Count; i++)
                if (Case.Line.Local) Show(Games[i], real);
                else for (; next[i] <= real + 1 / 60.0 / pace; next[i] += Case.FrameTime(chance)) if (next[i] >= real) Show(Games[i], next[i]);
        }
        return this;
    }

    private void Show(Game g, double now)
    {
        if (g.Me.Stage == Stage.Dead && g.Boards == null) return;
        g.Frame(now);
        var mine = Pairs.Where(p => p.Game == g).Select(p => p.Watcher).ToList();
        foreach (Watcher w in mine) w.See(now);
        for (int i = 0; i < mine.Count; i++)
            for (int j = i + 1; j < mine.Count; j++)
            {
                Watcher a = mine[i], b = mine[j];
                if (Math.Min(a.Sight, b.Sight) < 0.1 || !(a.Carried || b.Carried) || a.Other == g.Me || b.Other == g.Me) continue;
                Vector3D d = a.Rel - b.Rel;
                double gap = Gap(d, a.Other, b.Other);
                if (gap >= 0) continue;
                if (g.True(a.Other) is { } ta && g.True(b.Other) is { } tb && (ta.Seen.At - tb.Seen.At).Length() < 1e4)
                {
                    Vector3D t = ta.Seen.At - tb.Seen.At; Vector3D l = g.Drawn.Across(t);
                    if (Gap(new Vector3D(l.X, l.Y, Vector3D.Dot(t, g.Drawn.Axis)), a.Other, b.Other) < 0.5) continue;
                }
                if (!Both.TryGetValue("IN EACH OTHER", out Fault? f)) Both["IN EACH OTHER"] = f = new Fault();
                f.Times++;
                if (-gap > f.Worst) (f.Worst, f.When) = (-gap, $"t={now:0.00} {g.Me.Name} ({g.Leg}) sees {a.Other.Name} ({a.Other.Stage}) at {a.Rel.Z:0} and {b.Other.Name} ({b.Other.Stage}) at {b.Rel.Z:0}, seen {100 * Math.Min(a.Sight, b.Sight):0}%");
            }
        Each?.Invoke(g, now);
    }

    private static double Gap(Vector3D d, Craft a, Craft b) => Math.Max(Math.Abs(d.Z) - a.Half - b.Half, Math.Max(Math.Abs(d.X) - (a.X + b.X) / 2, Math.Abs(d.Y) - (a.Y + b.Y) / 2));
}
