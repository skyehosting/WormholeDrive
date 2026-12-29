using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace Eyes;

enum Stage { World, Lane, Out, Early, Dead }

/// <summary>What a server's owner may set (WormholeConfig, within its limits in Sane()).</summary>
sealed record Settings
{
    public double Pull = 50, MinExit = 50, ExitSpeed = 0, Spare = 2, Cruise = 100, MinTrip = 6;
    public bool OwnLanes, TellsCourse = true;
    /// <summary>Ships come out where they went in; not: through the middle, as with a server from before 0.9.6.</summary>
    public bool KeepsPlaces = true;
}

/// <summary>One ship, or somebody on foot. Told in metres along and aside of the line it is on.</summary>
sealed class Craft(string name, double x, double y, double z)
{
    public string Name => name;
    public double X => x; public double Y => y; public double L => z;
    public double Half => z / 2;
    public double Wide => Math.Sqrt(x * x + y * y) / 2;
    public double Extent => Math.Sqrt(x * x + y * y + z * z);
    public Bubble Skin { get; } = Skins.Of(x, y, z);

    public Stage Stage = Stage.World;
    public double Z;                 // its middle, along
    public Vector3D Off;             // across, up
    public double Speed;
    public Vector3D OffSpeed;
    public Quaternion Leans = Quaternion.Identity; // against the way it flies
    /// <summary>(ship, server's clock, seconds since it was let out or -1) -> m/s2 along and aside.</summary>
    public Func<Craft, double, double, (double Along, Vector3D Aside)>? Pilot;
    public double DiesAt = double.PositiveInfinity, ThrottlesAt = double.PositiveInfinity;

    public bool Told, WasTold;
    public double ToldAt = double.NaN, UntoldAt = double.NaN, TakenAt = double.NaN, OutAt = double.NaN, SternOutAt = double.NaN, Drawn = double.NaN, AskAgain, WasZ = double.NaN;
    public int Lane = -1;
    public Course Course;
    public double Seconds, Since, SpeedIn, SpeedOut, DepthIn, HoldsOutFor;
    public Vector3D WentIn;
    public bool? Runs;
    public bool Announced;
}

static class Skins
{
    private static readonly Dictionary<(double, double, double), Bubble> Made = [];
    public static Bubble Of(double x, double y, double z)
    {
        lock (Made)
        {
            if (Made.TryGetValue((x, y, z), out Bubble? b)) return b;
            double step = Math.Max(2.5, Math.Max(x, Math.Max(y, z)) / 24);
            int nx = Math.Max(1, (int)Math.Round(x / step)), ny = Math.Max(1, (int)Math.Round(y / step)), nz = Math.Max(1, (int)Math.Round(z / step));
            var all = new List<(Vector3D, double)>();
            for (int a = 0; a < nx; a++) for (int c = 0; c < ny; c++) for (int d = 0; d < nz; d++)
                if (a == 0 || c == 0 || d == 0 || a == nx - 1 || c == ny - 1 || d == nz - 1)
                    all.Add((new Vector3D(-x / 2 + (a + 0.5) * x / nx, -y / 2 + (c + 0.5) * y / ny, -z / 2 + (d + 0.5) * z / nz), 0.87 * step));
            return Made[(x, y, z)] = Bubble.Round(all);
        }
    }
}

/// <summary>The server, written after Boarding.cs and TripRunner.cs of the plugin (not after the designer's Crossing.cs).</summary>
sealed class Server(double radius, double radiusOut, double trip, bool gate, double turned, Settings rules)
{
    private const double Opening = 10; // MouthCycle.ShipOpeningSeconds
    public Settings Rules => rules;
    public double R => radius; public double R2 => radiusOut; public bool Gate => gate; public double Trip => trip;
    public double Now;
    public List<Craft> Ships { get; } = [];
    public Way In { get; } = new(new Vector3D(1_100_200.3, 250_000.1, -780_100.7), Vector3D.Normalize(new Vector3D(-0.3, 0.2, 0.93)));
    public Way Out { get; } = new(new Vector3D(-2_300_400.9, -650_000.4, -3_120_300.2), Spin(Vector3D.Normalize(new Vector3D(-0.3, 0.2, 0.93)), turned));
    public double ExitOpensAt = gate ? -1e4 : double.PositiveInfinity;
    public double ShutAt = double.PositiveInfinity, GateBusyUntil = double.NegativeInfinity;
    private readonly List<(Craft Who, Vector3D Off, double ClearAt)> _out = [];
    private int _lane = 40;
    public List<(double At, Craft Who, string What)> Words { get; } = [];
    public List<(double At, bool On)> ExitPassing { get; } = [];

    private static Vector3D Spin(Vector3D v, double degrees) => degrees == 0 ? v : Vector3D.Normalize(Vector3D.Transform(v, Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.3f, 0.8f, -0.2f)), (float)(degrees * Math.PI / 180))));
    public Way Early => new(In.Middle + (Out.Middle - In.Middle) * 0.4, Vector3D.Normalize(Out.Middle - In.Middle));
    public Way Line(Craft s) => s.Stage switch { Stage.World => In, Stage.Lane => new Way(TransitLanes.PositionOf(s.Lane), In.Axis), Stage.Out => Out, Stage.Early => Early, _ => In };
    public double DeepIn => Doorway.Deep(radius);
    public double DeepOut => Doorway.Deep(radiusOut);

    public (Vector3D At, Vector3D Speed, Quaternion Turn) Pose(Craft s)
    {
        Way l = Line(s);
        Quaternion straight = s.Stage is Stage.World or Stage.Lane ? Flying.Frame(In.Axis) : Flying.Turns(In.Axis, l.Axis) ? Flying.Out(In.Axis, l.Axis, Flying.Frame(In.Axis)) : Flying.Frame(In.Axis);
        return (l.Place(s.Z, s.Off), l.Axis * s.Speed + Vector3D.Transform(s.OffSpeed, Flying.Frame(l.Axis)), Quaternion.Normalize(straight * s.Leans));
    }

    public void Tick(double dt)
    {
        Now += dt;
        foreach (Craft s in Ships.Where(s => s.Stage != Stage.Dead && Now >= s.DiesAt)) { s.Stage = Stage.Dead; Words.Add((Now, s, "dead")); }
        foreach (Craft s in Ships.Where(s => s.Stage is Stage.World or Stage.Out or Stage.Early))
        {
            bool free = s.Stage == Stage.World || Now - s.OutAt > (s.Half * 2 + DeepOut) / Math.Max(1, s.SpeedOut); // (NoSteeringBefore)
            if (s.Pilot is { } p && free)
            {
                (double along, Vector3D aside) = p(s, Now, s.Stage == Stage.World ? -1 : Now - s.OutAt);
                (s.Speed, s.OffSpeed) = (s.Speed + along * dt, s.OffSpeed + aside * dt);
            }
            s.Z += s.Speed * dt; s.Off += s.OffSpeed * dt;
        }
        foreach (Craft s in Ships.Where(s => s.Stage == Stage.World).ToList()) Board(s, dt);
        foreach (Craft s in Ships.Where(s => s.Stage == Stage.Lane).OrderBy(s => s.TakenAt).ToList()) Ride(s, dt); // (TripRunner._trips: in the order they were taken in)
        foreach (Craft s in Ships.Where(s => s.Stage == Stage.Out && double.IsNaN(s.SternOutAt) && (s.Z >= s.Half || Now - s.OutAt > 60)).ToList())
        {
            s.SternOutAt = Now;
            if (!Ships.Any(o => o.Stage == Stage.Out && double.IsNaN(o.SternOutAt))) ExitPassing.Add((Now, false));
        }
    }

    // Boarding.Near :70, Draw :109, Tick :125
    private void Board(Craft s, double dt)
    {
        double off = s.Off.Length();
        // (Boarding.Near, crossed: a ship that was refused, or not asked yet, is asked a last time as its middle goes through the plane.)
        bool crossed = !double.IsNaN(s.WasZ) && s.WasZ <= 0 && s.Z > 0;
        s.WasZ = s.Z;
        bool shut = Now >= ShutAt;
        if (!s.Told)
        {
            if (shut || !crossed && (Now < s.AskAgain || s.Speed <= 0.2 || s.Z < -(s.Speed + 25 + s.Extent))) return;
            s.AskAgain = Now + 0.5;
            if (!crossed && s.Z > 0 || off > radius) return;
            if (s.Wide + off > 1.1 * radius) { s.AskAgain = Now + 4; return; }
            (s.Told, s.WasTold, s.ToldAt, s.Drawn) = (true, true, Now, double.NaN);
            Words.Add((Now, s, "boarding"));
            if (!gate && double.IsPositiveInfinity(ExitOpensAt) && trip < Opening + rules.Spare) ExitOpensAt = Now;
            return;
        }
        if (s.Z > 0 && (s.Z >= s.Half + DeepIn || shut)) { s.Told = false; Take(s); return; }
        if (!shut && rules.Pull > 0 && s.Z + s.Half > 0)
        {
            double drawn = Math.Max(Math.Max(double.IsNaN(s.Drawn) ? 0 : s.Drawn, s.Speed), 0);
            s.Drawn = drawn >= rules.Pull ? drawn : Math.Min(rules.Pull, drawn + 15 * dt);
            s.Speed = Math.Max(s.Speed, Math.Min(s.Drawn, Math.Max(rules.Pull, s.Speed)));
            s.OffSpeed *= 1 - Math.Min(1, 1.5 * dt);
        }
        if (s.Z < -(s.Half + 50 + 2 * s.Speed) || off > 1.5 * radius || s.Z <= -s.Half && Now - s.ToldAt > 20 || shut)
        {
            s.Told = false;
            Words.Add((Now, s, "not boarding"));
        }
    }

    // TripRunner.Start :71
    private void Take(Craft s)
    {
        s.Seconds = Math.Max(trip, double.IsInfinity(ExitOpensAt) ? (trip < Opening + rules.Spare ? Opening + rules.Spare : 0) : Opening + rules.Spare - Math.Max(0, Now - ExitOpensAt));
        List<Craft> line = rules.OwnLanes ? [] : Ships.Where(o => o.Stage == Stage.Lane && TransitLanes.MayJoin(rules.Cruise, Now - o.Since, s.Seconds)).ToList();
        s.SpeedIn = Math.Max(1, s.Speed);
        s.SpeedOut = rules.ExitSpeed > 0 ? rules.ExitSpeed : Math.Max(rules.MinExit, s.Speed);
        s.Lane = line.Count > 0 ? line[0].Lane : _lane++;
        s.Since = line.Count > 0 ? line[0].Since : Now;
        s.Course = Course.Join(line.Select(o => (o.Course, o.Skin)).ToList(), s.Skin, s.Seconds, radius, s.Half, s.Name[0] * 7 % 64, s.SpeedIn - rules.Cruise, s.SpeedOut - rules.Cruise);
        (s.WentIn, s.DepthIn, s.Off, s.OffSpeed, s.TakenAt, s.Stage, s.Runs) = (s.Off, s.Z, default, default, Now, Stage.Lane, null);
        s.Z = rules.Cruise * (Now - s.Since) + s.Course.Along(0, false);
        s.Speed = rules.Cruise + 60 * (s.Course.Along(1 / 60.0, false) - s.Course.Along(0, false));
        Words.Add((Now, s, "ride"));
    }

    /// <summary>Across and up from the exit's middle as it is let out: as far as at the entrance, in a smaller one nearer, and its hull stays a tenth of the radius off the edge.</summary>
    public Vector3D OutOff(Craft s)
    {
        double off = s.WentIn.Length();
        return !rules.KeepsPlaces || off < 1e-6 ? default : s.WentIn / off * Math.Max(0, Math.Min(off * Math.Min(1, radiusOut / radius), 0.9 * radiusOut - s.Wide));
    }

    // (ExitQueue: whoever has ten metres to spare beside one that is still in the ring needn't wait for it, but stays as far behind it as it went in.)
    private bool Clear(Craft s) => _out.All(o => Now >= o.ClearAt || (o.Off - OutOff(s)).Length() >= o.Who.Wide + s.Wide + 10 && Now - o.Who.OutAt >= s.TakenAt - o.Who.TakenAt);

    // TripRunner.Advance :433, Fly, Arrive
    private void Ride(Craft s, double dt)
    {
        double age = Now - s.TakenAt, left = s.Seconds - age;
        if (age >= s.ThrottlesAt)
        {
            (s.Stage, s.OutAt, s.Z, s.Speed) = (Stage.Early, Now, 0, s.SpeedOut);
            Words.Add((Now, s, "early"));
            return;
        }
        if (left <= Opening + rules.Spare && double.IsPositiveInfinity(ExitOpensAt)) ExitOpensAt = Now;
        if (left < 1.2 && !s.Announced) { s.Announced = true; ExitPassing.Add((Now, true)); }
        if (left <= s.Course.Running)
            s.Runs ??= !Ships.Any(o => o != s && o.Stage == Stage.Lane && o.Lane == s.Lane && o.Course.Home > s.Course.Home) && Ships.Any(o => o != s && o.Stage == Stage.Lane && o.Lane == s.Lane);
        if (left <= 1e-6 && Now - ExitOpensAt >= Opening && Now >= GateBusyUntil && -left >= s.HoldsOutFor && Clear(s) && !Ships.Any(o => o.Stage == Stage.Lane && o.TakenAt < s.TakenAt && Now - o.TakenAt - o.Seconds >= Math.Max(0, o.HoldsOutFor) && !Clear(o)))
        {
            (s.Stage, s.OutAt, s.Z, s.Speed, s.Off) = (Stage.Out, Now, -(s.Half + DeepOut), s.SpeedOut, OutOff(s));
            ExitPassing.Add((Now, true));
            _out.Add((s, s.Off, Now + Math.Min(15, (2 * s.Half + DeepOut) / Math.Max(1, s.SpeedOut) + 1)));
            Words.Add((Now, s, "out"));
            return;
        }
        double z = rules.Cruise * (Now - s.Since) + s.Course.Along(Math.Min(age, s.Seconds), s.Runs == true);
        (s.Speed, s.Z) = ((z - s.Z) / dt, z);
        // (It is turned to face its way, from 1 s on, in 8 s: Place :421.)
        double k = Math.Clamp((age - 1) / 8, 0, 1);
        if (k > 0) s.Leans = Quaternion.Slerp(s.Leans, Quaternion.Identity, (float)Math.Min(1, dt * 0.6 * k + (k >= 1 ? 1 : 0)));
    }
}
