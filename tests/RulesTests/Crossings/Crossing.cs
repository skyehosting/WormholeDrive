using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>What a server may do otherwise than today's.</summary>
[Flags]
enum Server
{
    Today = 0,
    /// <summary>To try out: a follower starts in the lane as far behind the one ahead as it really was (never nearer than its place in the line), not a mist's length back.</summary>
    RealGap = 1,
    /// <summary>ShipsSway on: every ship sways and leans on its own course.</summary>
    Sways = 2,
    /// <summary>With rock right behind the exit (0.8.4, a station's gate): ships are put out in front of it.</summary>
    InFront = 4,
    /// <summary>Everybody gets a lane of their own.</summary>
    Alone = 8,
    /// <summary>A server from before 0.9.6: every ship comes out through the middle of the exit, not where it went in.</summary>
    Middle = 32,
}

/// <summary>
/// The server's side of one wormhole, a step at a time (60 a second): Boarding.cs (told, pulled, taken), TripRunner.cs (its lane, its
/// place in the line, when and how it is let out). The sums are the plugin's own Rules; only the order of things is written again here.
/// </summary>
sealed class Crossing(double radius, double tripSeconds, bool gate, Server kind = Server.Today, double cruise = 100, double turnedBy = 0, double exitRadius = 0)
{
    public const double Usual = 1 / 60.0;
    /// <summary>How long the step is that is being made: in single player as long as the player's own frame.</summary>
    private double Step = Usual;
    private const double Pull = 50, PullHarder = 15, Notice = 1, NoticeMetres = 25, TellFirst = 1.2; // WormholeConfig.PullSpeed, Boarding.cs :38-41, TripRunner.cs :39
    private int _next = 21;
    private readonly ExitQueue _exits = new();

    public Server Kind => kind;
    public bool Gate => gate;
    public double Cruise => cruise;
    public double Radius => radius;
    public double Deep { get; } = Doorway.Deep(radius);
    /// <summary>The exit may be of another size (two stations' gates).</summary>
    public double RadiusOut { get; } = exitRadius > 0 ? exitRadius : radius;
    public double DeepOut => Doorway.Deep(RadiusOut);
    public double Now { get; private set; }
    public List<Traveller> Ships { get; } = [];
    public double ExitOpensAt { get; private set; } = gate ? -1000 : double.PositiveInfinity;
    /// <summary>What is told to everybody about an opening: a ship passes it (On) or has (Off).</summary>
    public List<(double At, bool On)> ExitPassing { get; } = [];
    public List<(double At, bool On)> EntrancePassing { get; } = [];
    /// <summary>A trip that is broken off: this ship leaves its lane for somewhere far away at that time.</summary>
    public Dictionary<Traveller, double> ThrownOut { get; } = [];
    /// <summary>The ring is shut from then on: whoever is in it with half their length is taken in at once, however little deep, and nobody else is (Boarding.cs).</summary>
    public double ShutAt { get; set; } = double.PositiveInfinity;
    /// <summary>All who look have only then come into the game.</summary>
    public double JoinsAt { get; set; } = double.NegativeInfinity;
    /// <summary>Somebody goes into the far gate the other way until then: nobody is let out of it meanwhile.</summary>
    public double BlockedUntil { get; set; } = double.NegativeInfinity;

    public Way Entrance { get; } = new(new Vector3D(1_234_567.8, -345_678.9, 456_789.1), Vector3D.Normalize(new Vector3D(0.6, 0.25, -0.76)));
    public Way Exit { get; } = new(new Vector3D(-4_234_567.8, 1_345_678.9, 2_456_789.1), Turned(Vector3D.Normalize(new Vector3D(0.6, 0.25, -0.76)), turnedBy));
    public Way LaneOf(Traveller s) => new(TransitLanes.PositionOf(s.Lane), Entrance.Axis);

    private static Vector3D Turned(Vector3D axis, double degrees) =>
        degrees == 0 ? axis : Vector3D.Normalize(Vector3D.Transform(axis, Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.2f, 0.9f, 0.35f)), (float)(degrees * Math.PI / 180))));

    /// <summary>How far ahead of a ship's middle the exit is as it is let out (RideNews.Ahead).</summary>
    public double AheadOf(Traveller s) => kind.HasFlag(Server.InFront) ? -(s.Hull.HalfLength + 10) : s.Hull.HalfLength + DeepOut;

    /// <summary>The order the server does it in (WormholeServer.Tick): the game's own motion, boarding, trips.</summary>
    public void Tick(double step = Usual)
    {
        Step = step;
        Now += Step;
        foreach (Traveller s in Ships.Where(s => s.Where != Stretch.Lane))
            Flies(s);
        foreach (Traveller s in Ships.Where(s => s.Where == Stretch.Entrance).ToList())
            Board(s);
        foreach (Traveller s in Ships.Where(s => s.Where == Stretch.Lane).ToList())
            Fly(s);
        foreach (Traveller s in Ships.Where(s => s.Where == Stretch.Exit && double.IsNaN(s.SternOutAt) && s.Z >= s.Hull.HalfLength))
        {
            s.SternOutAt = Now;
            if (!Ships.Any(o => o != s && o.Where == Stretch.Exit && double.IsNaN(o.SternOutAt)))
                ExitPassing.Add((Now, false));
        }
    }

    private void Flies(Traveller s)
    {
        if (s.Pilot is { } pilot)
        {
            (double along, Vector3D aside) = pilot(s, s.Where == Stretch.Exit ? Now - s.OutAt : -1);
            s.Speed = Math.Max(0, s.Speed + along * Step);
            s.AsideSpeed += aside * Step;
        }
        if (s.StopsAt is { } stop && s.Where == Stretch.Entrance)
            s.Speed = Math.Min(s.Speed, Math.Sqrt(2 * 20 * Math.Max(0, -stop - s.Nose)));
        s.Z += s.Speed * Step;
        s.Aside += s.AsideSpeed * Step;
    }

    private void Board(Traveller s)
    {
        double half = s.Hull.HalfLength;
        if (!s.Boarding && s.StopsAt == null && s.Speed > 0.2 && s.Z >= -(s.Speed * Notice + NoticeMetres + s.Hull.Extent) && s.Aside.Length() < radius)
        {
            s.BegunAt = Now;
            EntrancePassing.Add((Now, true));
            if (!gate && double.IsPositiveInfinity(ExitOpensAt) && new ExitCue(MouthCycle.ShipOpeningSeconds, 2).AtOnce(tripSeconds))
                ExitOpensAt = Now;
        }
        if (double.IsNaN(s.TouchedAt) && s.Z + half > 0)
            s.TouchedAt = Now;
        if (Now >= ShutAt && s.Z <= 0)
            s.StopsAt ??= 30;
        if (s.Boarding && (s.Z >= half + Deep || Now >= ShutAt && s.Z > 0))
        {
            TakeIn(s);
            if (!Ships.Any(o => o.Where == Stretch.Entrance && o.Boarding))
                EntrancePassing.Add((Now, false));
        }
        else if (s.Boarding && s.Z + half > 0 && s.Speed < Pull)
            s.Speed = Math.Min(Pull, s.Speed + PullHarder * Step);
    }

    private void TakeIn(Traveller s)
    {
        double half = s.Hull.HalfLength;
        s.Seconds = Math.Max(tripSeconds, new ExitCue(MouthCycle.ShipOpeningSeconds, 2).Least(Now - ExitOpensAt));
        List<Traveller> line = kind.HasFlag(Server.Alone) ? [] : Ships.Where(o => o.Where == Stretch.Lane).ToList();
        s.SpeedIn = Math.Max(1, s.Speed);
        s.ExitSpeed = Math.Max(50, s.Speed);
        s.Lane = line.Count > 0 ? line[0].Lane : _next++;
        s.Since = line.Count > 0 ? line[0].Since : Now;
        s.Course = Course.Join(line.Select(o => (o.Course, o.Hull.Bubble)).ToList(), s.Hull.Bubble, s.Seconds, radius, half, s.Name.Sum(c => 37 * c), s.SpeedIn - cruise, s.ExitSpeed - cruise);
        if (kind.HasFlag(Server.RealGap) && line.MinBy(o => o.Course.Home) is { } ahead)
        {
            double flown = ahead.Hull.HalfLength - half + ahead.SpeedIn * (Now - ahead.TakenAt), from = ahead.Z - cruise * (Now - s.Since) - flown;
            s.Course = s.Course with { Behind = Math.Max(0, (s.Course with { Behind = 0 }).Along(0, false) - from) };
        }
        s.Flight = new Flight(s.Seconds, radius, s.Z, AheadOf(s), s.SpeedIn, s.ExitSpeed);
        s.WentIn = s.Aside;
        (s.Where, s.TakenAt) = (Stretch.Lane, Now);
        (s.Aside, s.AsideSpeed) = (Vector3D.Zero, Vector3D.Zero);
        s.Z = cruise * (Now - s.Since) + s.Course.Along(0, false);
    }

    private void Fly(Traveller s)
    {
        double t = Math.Min(Now - s.TakenAt, s.Seconds);
        if (t > s.Seconds - s.Course.Running)
            s.Runs ??= !Ships.Any(o => o != s && o.Where == Stretch.Lane && o.Lane == s.Lane && o.Course.Home > s.Course.Home) && Ships.Any(o => o != s && o.Where == Stretch.Lane && o.Lane == s.Lane);
        double left = s.Seconds - (Now - s.TakenAt), half = s.Hull.HalfLength;
        if (ThrownOut.TryGetValue(s, out double thrown) && Now >= thrown)
        {
            (s.Where, s.OutAt, s.Z) = (Stretch.Away, Now, 0);
            return;
        }
        if (left <= 12 && double.IsPositiveInfinity(ExitOpensAt))
            ExitOpensAt = Now;
        if (left < TellFirst && !s.Announced)
        {
            s.Announced = true;
            ExitPassing.Add((Now, true));
        }
        if (left + s.HeldFor <= 1e-6 && Now - ExitOpensAt >= MouthCycle.ShipOpeningSeconds && Now >= BlockedUntil && _exits.Turn(0, Ships.IndexOf(s), Outward(s), Now))
        {
            (s.Where, s.OutAt, s.Speed) = (Stretch.Exit, Now, s.ExitSpeed);
            s.Z = -AheadOf(s);
            s.Aside = OutAside(s);
            ExitPassing.Add((Now, true));
            _exits.Leaves(0, Ships.IndexOf(s), Outward(s), Now);
            return;
        }
        double z = cruise * (Now - s.Since) + s.Course.Along(t, s.Runs == true);
        s.Speed = Now - s.TakenAt < Step / 2 ? s.SpeedIn : (z - s.Z) / Step;
        s.Z = z;
        if (kind.HasFlag(Server.Sways))
        {
            (double across, double up) = s.Course.Sway(t);
            var aside = new Vector3D(across, up, 0);
            (s.AsideSpeed, s.Aside) = ((aside - s.Aside) / Step, aside);
        }
    }

    /// <summary>Ships come out where they went in, not through the middle.</summary>
    public bool KeepsPlaces => (kind & (Server.Middle | Server.InFront)) == 0;

    /// <summary>Where a ship comes out, across and up from the middle of the exit (RideNews.Place).</summary>
    public Vector3D OutAside(Traveller s) => KeepsPlaces ? PlaceAcross.AtExit(s.WentIn, radius, RadiusOut, s.Hull.Width) : Vector3D.Zero;

    private Outbound Outward(Traveller s) => new(OutAside(s), s.Hull.Width / 2, 2 * s.Hull.HalfLength, kind.HasFlag(Server.InFront) ? 0 : 2 * s.Hull.HalfLength + DeepOut, s.ExitSpeed, 0) { TakenIn = s.TakenAt };

    public Way LineOf(Traveller s) => s.Where switch
    {
        Stretch.Entrance => Entrance,
        Stretch.Lane => LaneOf(s),
        Stretch.Exit => Exit,
        _ => new Way(new Vector3D(7e6, 7e6, 7e6), Entrance.Axis),
    };

    /// <summary>How it is turned: straight along its tunnel, and turned with it as it is let out (TripRunner.Arrive).</summary>
    public Quaternion Turned(Traveller s) => s.Where == Stretch.Exit && s.Stranger == null && Flying.Turns(Entrance.Axis, Exit.Axis) ? Flying.Out(Entrance.Axis, Exit.Axis, Flying.Frame(Entrance.Axis)) : Flying.Frame(Entrance.Axis);

    /// <summary>Where it stands in the world, and how fast it flies.</summary>
    public (Vector3D At, Vector3D Speed) Place(Traveller s)
    {
        if (s.Stranger is { } way)
            return way(Now);
        Way line = LineOf(s);
        return (line.Place(s.Z, s.Aside), line.Place(s.Z + s.Speed, s.Aside + s.AsideSpeed) - line.Place(s.Z, s.Aside));
    }
}
