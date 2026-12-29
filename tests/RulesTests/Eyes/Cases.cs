using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace Eyes;

/// <summary>Random situations, each told whole by its family and its number.</summary>
static class Cases
{
    public static readonly string[] Families = ["base", "hitch", "split", "rules", "speeds", "slant", "falter", "dies", "early", "outpilot", "people", "lanes", "shut", "sizes", "waits", "cameras", "pace", "askew", "short", "swap", "abreast", "splitword", "boards"];

    private static readonly (string Name, double X, double Y, double Z)[] Hulls =
        [("tiny", 5, 5, 10), ("narrow", 5, 5, 40), ("fighter", 10, 5, 15), ("corvette", 15, 7.5, 40), ("hauler", 20, 12.5, 90), ("freighter", 30, 20, 150), ("carrier", 75, 50, 300), ("titan", 150, 80, 500), ("person", 1, 1, 2)];

    /// <param name="middle">With a server from before 0.9.6, which lets all out through the middle.</param>
    public static Case Make(string family, int number, bool middle = false)
    {
        var r = new Random(number * 100 + Array.IndexOf(Families, family));
        double Between(double a, double b) => a + (b - a) * r.NextDouble();
        T Of<T>(params T[] all) => all[r.Next(all.Length)];
        double radius = family == "sizes" ? Of(2.5, 5, 7.5, 250, 500) : Of(10.0, 10, 12, 15, 15, 20, 30, 30, 30, 50, 80, 120);
        bool gate = r.NextDouble() < 0.4;
        double radius2 = gate && r.NextDouble() < 0.3 ? Of(10.0, 15, 30, 50, 120) : radius;
        double least = Math.Min(radius, radius2);
        double trip = family == "short" ? Of(1.0, 2, 3, 4, 5) : Of(6.0, 6, 8, 12, 20, 20, 40);
        var rules = new Settings { MinTrip = trip, KeepsPlaces = !middle };
        if (family == "rules")
            rules = rules with { Pull = Of(0.0, 10, 50, 150, 300), MinExit = Of(0.0, 10, 50, 150, 300), ExitSpeed = r.NextDouble() < 0.5 ? Of(5.0, 20, 50, 100, 300) : 0, Spare = Of(0.0, 2, 10), Cruise = Of(0.0, 15, 50, 100, 110), TellsCourse = r.NextDouble() < 0.7 };
        if (family == "lanes") rules = rules with { OwnLanes = true };
        if (family == "falter" && r.NextDouble() < 0.6) rules = rules with { Pull = 0 };
        var server = new Server(radius, radius2, trip, gate, gate ? Of(0.0, 30, 95, 180) : 0, rules);

        Line line = r.Next(5) switch
        {
            0 or 1 => new Line("single") { Local = true },
            2 => new Line("50 ms") { Delay = 0.05, Jitter = 0.004, Thinned = true },
            3 => new Line("150 ms, uneven") { Delay = 0.15, Jitter = 0.03, Thinned = true, Lost = 0.02 },
            _ => new Line("100 ms, stands between") { Delay = 0.1, Jitter = 0.01, Thinned = true, Stiff = true },
        };
        if (family == "split") line = new Line("split") { Delay = Between(0.03, 0.25), Jitter = 0.01, SplitJitter = Of(0.03, 0.08, 0.2), Lost = Of(0, 0.05, 0.15), News = Of(-0.03, 0, 0.3, 0.9), NewsJitter = Of(0, 0.3), Thinned = true };
        if (family == "splitword") line = new Line("split, but the trip told in time") { Delay = Between(0.03, 0.25), Jitter = 0.01, SplitJitter = Of(0.03, 0.08, 0.2), Lost = Of(0, 0.05, 0.15), News = -0.03, NewsJitter = 0, Thinned = true };
        if (family == "pace") line = new Line("slow server") { Delay = 0.05, Jitter = 0.005, Thinned = true, Pace = Of(0.9, 0.7, 0.5) };

        double frame = family == "hitch" ? Of(0.005, 0.0167, 0.033, 0.06) : Of(0.0083, 0.0167, 0.0167, 0.033);
        double hangs = family == "hitch" ? 0.01 : 0.001;
        Func<Random, double> frames = c => frame * (1 + 0.3 * (2 * c.NextDouble() - 1)) + (c.NextDouble() < hangs ? Of2(c, 0.05, 0.3) : 0);

        var fits = Hulls.Where(h => h.Name != "person" && Math.Sqrt(h.X * h.X + h.Y * h.Y) / 2 < 0.85 * least).ToArray();
        if (fits.Length == 0) fits = [("mite", 1.5, 1.5, 3)];
        int n = Of(2, 2, 2, 3, 3, 4, 6);
        double v = Of(20.0, 50, 50, 80, 100, 100, 200, 300), nose = -4 * v - 60;
        var told = new List<string>();
        for (int i = 0; i < n; i++)
        {
            (string Name, double X, double Y, double Z) h = fits[r.Next(fits.Length)];
            if (family == "people" && r.NextDouble() < 0.5) h = Hulls[^1];
            double mine = v;
            if (family == "speeds" || family == "rules" && r.NextDouble() < 0.3) mine = Of(15.0, 30, 50, 80, 120, 200, 300);
            var s = new Craft("ABCDEF"[i].ToString(), h.X, h.Y, h.Z) { Speed = mine };
            s.Z = nose - s.Half;
            double free = Math.Max(0, 0.9 * radius - s.Wide), a = Between(0, 2 * Math.PI), off = free * Math.Sqrt(r.NextDouble()) * Of(0.3, 1);
            s.Off = new Vector3D(off * Math.Cos(a), off * Math.Sin(a), 0);
            double gap = Of(5.0, 20, 50, 100, 200, 350) * Between(0.8, 1.2);
            if (mine != v) s.Z = -(-nose / v + (i == 0 ? 0 : Between(0, 6))) * mine - s.Half; // (each comes at a time of its own: anybody may be first)
            else nose = s.Z - s.Half - gap;
            if (family == "abreast" && i % 2 == 1)
            {
                // (Beside the one before it, somewhere along its length, and not in it.)
                Craft beside = server.Ships[i - 1];
                double apart = (beside.X + s.X) / 2 + Between(1, 6), half = Math.Min(free, radius) , shift = apart / 2;
                if (Math.Max(shift + s.X / 2, shift + beside.X / 2) < 0.95 * radius)
                {
                    (beside.Off, s.Off) = (new Vector3D(-shift, 0, 0), new Vector3D(shift, 0, 0));
                    s.Z = beside.Z + Between(-1, 1) * (beside.Half + s.Half);
                    nose = Math.Min(s.Z - s.Half, beside.Z - beside.Half) - gap;
                }
            }
            string more = "";
            double begins = r.NextDouble();
            switch (family)
            {
                case "slant" when i > 0 || r.NextDouble() < 0.5:
                {
                    double slope = Math.Tan(Between(4, 22) * Math.PI / 180), b = Between(0, 2 * Math.PI), turnsAt = Between(0.5, 2.5) * radius + s.Half;
                    var way = new Vector3D(Math.Cos(b), Math.Sin(b), 0);
                    Vector3D aim = s.Off * 0.5;
                    s.Off = aim + way * slope * Math.Max(0, -s.Z - turnsAt);
                    // (Steers for the opening from the side, and straightens before it.)
                    s.Pilot = (c, now, outFor) => c.Stage != Stage.World ? default : (0, ((aim + way * slope * Math.Max(0, -c.Z - turnsAt)) - c.Off) * 4 - (c.OffSpeed - way * (-c.Z > turnsAt ? -slope * c.Speed : 0)) * 4);
                    more = $", comes {Math.Atan(slope) * 57.3:0} degrees from the side";
                    break;
                }
                case "falter" when i > 0 || r.NextDouble() < 0.4:
                {
                    double where = Between(-1.5, 1) * (s.Half + server.DeepIn), brake = Between(15, 60); bool backs = r.NextDouble() < 0.6, on = r.NextDouble() < 0.3; double waits = Between(1, 5); double stopped = double.NaN;
                    s.Pilot = (c, now, outFor) =>
                    {
                        if (c.Stage != Stage.World || c.Z < where && double.IsNaN(stopped)) return default;
                        if (double.IsNaN(stopped)) stopped = now;
                        double wants = now - stopped > waits && on ? mine : backs ? -30 : 0;
                        return (Math.Clamp((wants - c.Speed) * 5, -brake, brake), default);
                    };
                    more = $", brakes at {where:0} m{(backs ? " and backs out" : "")}{(on ? $", goes on after {waits:0.0} s" : "")}";
                    break;
                }
                case "dies" when r.NextDouble() < 0.6: s.DiesAt = 4 + Between(0, trip + 6); more = $", destroyed at {s.DiesAt:0.0} s"; break;
                case "early" when r.NextDouble() < 0.5: s.ThrottlesAt = Between(2.5, Math.Max(3, trip)); more = $", leaves early {s.ThrottlesAt:0.0} s after it was taken in"; break;
                case "outpilot":
                {
                    int what = r.Next(5); double hard = Between(10, 40), side = Between(5, 30) * Of(-1, 1), until = Between(1, 6);
                    s.Pilot = (c, now, outFor) => outFor < 0 || c.Stage != Stage.Out ? default : what switch
                    {
                        0 => (c.Speed > 1 ? -hard : 0, default),
                        1 => (c.Speed < 300 ? hard : 0, default),
                        2 => (0, outFor < until + 2 ? new Vector3D(side, 0.3 * side, 0) : default),
                        3 => (c.Speed > -80 ? -hard : 0, new Vector3D(outFor < 3 ? side : 0, 0, 0)),
                        _ => default,
                    };
                    more = ", outside " + new[] { $"brakes with {hard:0}", $"runs with {hard:0}", $"turns aside with {side:0}", $"turns back with {hard:0}", "flies on" }[what];
                    break;
                }
                case "askew": { double yaw = Between(10, 40) * Of(-1, 1); s.Leans = Quaternion.CreateFromYawPitchRoll((float)(yaw * Math.PI / 180), 0.1f, 0.3f); more = $", {yaw:0} degrees askew"; break; }
                case "swap": s.HoldsOutFor = r.NextDouble() < 0.5 ? Between(0.1, 4) : 0; more = s.HoldsOutFor > 0 ? $", its landing {s.HoldsOutFor:0.0} s late" : ""; break;
            }
            server.Ships.Add(s);
            told.Add($"{s.Name} {h.Name} {mine:0} m/s from {s.Z:0} m ({s.Off.X:0.0},{s.Off.Y:0.0}){more}");
        }
        if (family == "waits" && gate) server.GateBusyUntil = 4 + trip + Between(0, 25);
        if (family == "shut") server.ShutAt = 4 + Between(0, 5);
        var c = new Case
        {
            Number = number, Family = family, Server = server, Line = line, FrameTime = frames, Masked = r.NextDouble() < 0.0,
            Eyes = _ => null!,
        };
        string eyes = family == "cameras" ? Of("behind", "front", "round", "walks", "stern") : family == "people" ? "head" : "cockpit";
        c.Eyes = null!;
        Func<Craft, Eye> look = s => eyes switch
        {
            "behind" => new Eye(eyes, (_, _) => new Vector3D(0, 0.3 * s.Half, -s.Half - Math.Max(15, 1.2 * s.Half))),
            "front" => new Eye(eyes, (_, _) => new Vector3D(0, 0.3 * s.Half, s.Half + Math.Max(15, 1.2 * s.Half))),
            "round" => new Eye(eyes, (_, t) => new Vector3D(Math.Sin(t) * Math.Min(1.5 * s.Half + 8, 0.6 * least), 0.2 * s.Half, Math.Cos(t) * (1.5 * s.Half + 10))),
            "walks" => new Eye(eyes, (_, t) => new Vector3D(0, 1, 0.8 * s.Half * Math.Sin(0.3 * t))),
            "stern" => new Eye(eyes, (_, _) => new Vector3D(0, 0, -s.Half + 1)),
            "head" => new Eye(eyes, (now, _) => new Vector3D(0, 0, now.Half > 1.5 ? now.Half - Math.Min(6, 0.35 * now.Half) : 0)),
            _ => new Eye(eyes, (_, _) => new Vector3D(0, 0, s.Half - Math.Min(6, 0.35 * s.Half))),
        };
        (int, double, int)? boards = family == "boards" ? (r.Next(n), 4 + Between(0, 2 * trip), r.Next(n)) : null;
        c = new Case { Boards = boards, Number = number, Family = family, Server = server, Line = line, FrameTime = frames, Eyes = look, Masked = false };
        c.Watchers.AddRange(server.Ships);
        c.Told = $"r {radius}{(radius2 != radius ? $" to {radius2}" : "")}, {(gate ? "gate" : "ship")} {trip} s, {line.Name}, {1000 * frame:0} ms frames, eyes {eyes}"
            + (family is "rules" or "falter" ? $", pull {rules.Pull} exit {rules.ExitSpeed}/{rules.MinExit} spare {rules.Spare} cruise {rules.Cruise} course {(rules.TellsCourse ? "told" : "not told")}" : "")
            + (family is "split" or "splitword" ? $", {line.Delay:0.00} s +{line.SplitJitter} each, lost {line.Lost}, news {line.News:+0.00}+{line.NewsJitter}" : "") + (family == "pace" ? $" at {line.Pace}" : "")
            + (boards is { } bo ? $", {"ABCDEF"[bo.Item1]} crosses to {"ABCDEF"[bo.Item3]} at {bo.Item2:0.0} s" : "") + (family == "shut" ? $", shuts at {server.ShutAt:0.0} s" : "") + "; " + string.Join("; ", told);
        return c;
    }

    private static T Of2<T>(Random c, params T[] all) => all[c.Next(all.Length)];
}
