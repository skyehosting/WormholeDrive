using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace Eyes;

/// <summary>A player's line to the server. Split: every ship's word comes on its own, so one ship's move may be heard frames before another's.</summary>
sealed record Line(string Name)
{
    public double Delay, Jitter, SplitJitter, Lost, News, NewsJitter, Pace = 1;
    public bool Thinned, Local, Stiff;
}

/// <summary>What one player looks from: how far ahead of their ship's middle, across and up, by the time.</summary>
sealed record Eye(string Name, Func<Craft, double, Vector3D> At);

/// <summary>One player's game, written after RideView, WormholeClient.Ride and ShipsFlyOn: what is told to the rules, and where the tunnel is drawn.</summary>
sealed class Game
{
    private readonly Server _s;
    private readonly Line _line;
    /// <summary>How fast the server's clock goes against the player's (added by the final plan: OutAt is told by the server's).</summary>
    public double Pace => _line.Pace;
    private readonly Eye _eye;
    private readonly bool _fly;
    private readonly Random _chance;
    private readonly List<(double Comes, Craft Who, Sighted Seen, Quaternion Turn)> _way = [];
    private readonly Dictionary<Craft, (Sighted Seen, double At, Quaternion Turn)> _has = [];
    private readonly Dictionary<Craft, Vector3D> _sent = [];
    private readonly List<(double Comes, string What, bool On)> _news = [];
    private readonly List<Craft> _dead = [];
    private int _words, _passes, _step;
    private double _lastNews;

    public Craft Me;
    /// <summary>From then on they are aboard this one instead (crossed over by jetpack).</summary>
    public (double At, Craft To)? Boards;
    public FlyOn<Craft> Fly { get; } = new();
    public List<string> Log { get; } = [];

    // The ride.
    private bool _boarding, _ride, _rideOver, _through, _exitKnown, _riding;
    private double _laneSince = double.NaN, _leftAt = double.NaN, _outSince = double.NaN, _passingUntil = double.NegativeInfinity, _last = double.NaN;
    private bool _ownExit;
    private Craft? _tripOf;
    private Flight? _flight;
    private readonly Settling _settling = new();
    // The passage (ShipsFlyOn.Find).
    private bool _passage, _passageTrip;
    private HashSet<Craft> _about = [];
    private double _lookedAt = double.NegativeInfinity;
    public bool EverPassage;

    public double Now, Wide, Self, EyeZ;
    public Leg Leg = Leg.Before;
    public Way Drawn;
    public Onlooker? Seen;
    public bool Aboard, EyesIn, OwnExit;
    public double EntranceZ = double.NaN, ExitZ = double.NaN; // of the tunnel as drawn, along Drawn, in the lane
    public Tilt Tilt = Tilt.None;
    public Vector3D Pivot, EyeAt;
    public double SkyCover, SkyFrom;
    public double SinceOut => double.IsNaN(_leftAt) ? double.NaN : Now - _leftAt;
    public bool HasTrip => _ride;

    public Game(Server s, Craft me, Line line, Eye eye, bool fly, int seed)
    {
        (_s, Me, _line, _eye, _fly, _chance, Wide) = (s, me, line, eye, fly, new Random(seed), s.R);
        Fly.Tells += (c, what) => Log.Add($"{Now:0.00} {Me.Name} of {c.Name}: {what}");
    }

    public void Send()
    {
        _step++;
        double usual = _line.Delay + _line.Jitter * _chance.NextDouble();
        bool lost = _chance.NextDouble() < _line.Lost;
        int n = 0;
        Vector3D mine = _s.Pose(Me).At;
        foreach (Craft c in _s.Ships)
        {
            n++;
            if (c.Stage == Stage.Dead) continue;
            (Vector3D at, Vector3D speed, Quaternion turn) = _s.Pose(c);
            double far = (at - mine).Length(), looks = far > 1e5 ? 1 : 0.5 * c.Extent / Math.Max(far, 1);
            int every = !_line.Thinned || c == Me || looks >= 0.05 ? 1 : looks >= 0.015 ? 2 : 4;
            bool moved = _sent.TryGetValue(c, out Vector3D was) && (was - at).LengthSquared() > 25e6;
            if (!moved && (lost || (_step + n) % every != 0)) continue;
            _sent[c] = at;
            _way.Add((_s.Now / _line.Pace + usual + _line.SplitJitter * _chance.NextDouble(), c, new Sighted(at, speed, _s.Now, HalfOf(c), WideOf(c)), turn));
        }
    }

    // (Party.Measure: by the corners of its box as it stands to the way it flies.)
    private static double HalfOf(Craft c) => Math.Abs(Vector3D.Dot(Vector3D.Transform(new Vector3D(0, 0, 1), c.Leans), new Vector3D(0, 0, 1))) * c.Half + Math.Abs(Vector3D.Transform(new Vector3D(1, 0, 0), c.Leans).Z) * c.X / 2 + Math.Abs(Vector3D.Transform(new Vector3D(0, 1, 0), c.Leans).Z) * c.Y / 2;
    private static double WideOf(Craft c)
    {
        double most = 0;
        for (int i = 0; i < 4; i++)
        {
            Vector3D v = Vector3D.Transform(new Vector3D((i & 1) == 0 ? c.X / 2 : -c.X / 2, (i & 2) == 0 ? c.Y / 2 : -c.Y / 2, c.Half), c.Leans);
            most = Math.Max(most, Math.Sqrt(v.X * v.X + v.Y * v.Y));
        }
        return most;
    }

    private void Take(double now)
    {
        for (int i = 0; i < _way.Count; i++)
            if (_way[i].Comes <= now)
            {
                (_, Craft who, Sighted seen, Quaternion turn) = _way[i];
                if (!_has.TryGetValue(who, out var had) || had.Seen.Time < seen.Time) _has[who] = (seen, now, turn);
            }
        _way.RemoveAll(w => w.Comes <= now);
        double Late(double at) => _lastNews = Math.Max(_lastNews, at / _line.Pace + _line.Delay + _line.News + _line.NewsJitter * _chance.NextDouble());
        for (; _words < _s.Words.Count; _words++)
        {
            (double at, Craft who, string what) = _s.Words[_words];
            if (what == "dead") { _dead.Add(who); _has.Remove(who); _way.RemoveAll(w => w.Who == who); }
            else if (who == Me && what is "boarding" or "not boarding" or "ride") _news.Add((Late(at), what, true));
        }
        for (; _passes < _s.ExitPassing.Count; _passes++) _news.Add((Late(_s.ExitPassing[_passes].At), "passing", _s.ExitPassing[_passes].On));
        while (_news.Count > 0 && _news[0].Comes <= now)
        {
            (_, string what, bool on) = _news[0];
            _news.RemoveAt(0);
            switch (what)
            {
                case "boarding": (_boarding, _riding, _rideOver) = (true, true, false); break;
                case "not boarding": _boarding = false; _riding = _ride; break;
                case "ride": (_ride, _riding, _tripOf) = (true, true, Me); break;
                case "passing": _passingUntil = on ? now + 90 : now + 0.7; break;
            }
        }
        _exitKnown |= now >= (_s.ExitOpensAt + 0.01) / _line.Pace + _line.Delay;
    }

    public (Sighted Seen, Quaternion Turn)? True(Craft c)
    {
        if (!_has.TryGetValue(c, out var h)) return null;
        double on = _line.Stiff ? 0 : Math.Min(Now - h.At, 1);
        return (h.Seen with { At = h.Seen.At + h.Seen.Speed * on, Time = h.Seen.Time + on }, h.Turn);
    }

    public void Frame(double now)
    {
        Now = now;
        Take(now);
        if (Boards is { } b && now >= b.At && b.To != Me && b.To.Stage == Stage.Lane && Me.Stage == Stage.Lane && True(Me) is { } from && True(b.To) is { } to && (from.Seen.At - to.Seen.At).Length() - Me.Half - b.To.Half < 60) { Me = b.To; Boards = null; Log.Add($"{now:0.00} crosses to {Me.Name}, drawn {(Fly.Ship(Me)?.Carried == true ? "elsewhere" : "where it is")}"); if (_ride) _tripOf = Me; }
        if (True(Me) is not { } self) return;
        double dt = double.IsNaN(_last) ? 0 : Math.Clamp(now - _last, 0, 0.5);
        _last = now;
        Sighted me = self.Seen with { Turn = self.Turn };
        Leg was = Leg;
        Leg = me.Lane >= 0 ? Leg.Lane : was == Leg.Lane ? Leg.After : was;
        if (Leg == Leg.Lane && was != Leg.Lane) _laneSince = now;
        if (Leg == Leg.After && was == Leg.Lane) _leftAt = now;
        double t = now - _laneSince;
        Vector3D eyeOff = _eye.At(Me, now);
        (EyesIn, Tilt, EntranceZ, ExitZ, SkyCover) = (false, Tilt.None, double.NaN, double.NaN, 0);
        Way? laneLine = null;
        double left = double.NaN, exitDrawn = double.PositiveInfinity;
        if (Leg == Leg.Before)
        {
            Drawn = _s.In;
            Place();
            Wide = _s.R;
            bool through = _boarding && !_rideOver && EyeZ > 0 && EyeZ < 4 * Me.Half + 200 + Doorway.Deep(_s.R) && Drawn.Aside(EyeAt).Length() < 3 * _s.R;
            EyesIn = _through = through;
        }
        else if (Leg == Leg.Lane)
        {
            Vector3D axis = _s.In.Axis, home = TransitLanes.PositionOf(me.Lane), centre = home + axis * Vector3D.Dot(me.At - home, axis);
            Craft trip = _tripOf ?? Me;
            if (_ride) _flight ??= new Flight(trip.Seconds, _s.R, trip.DepthIn, trip.Half + _s.DeepOut, trip.SpeedIn, trip.SpeedOut);
            Flight flight = _flight ?? new Flight(3600, Math.Max(_s.R, 30), trip.Half + Doorway.Deep(_s.R), 0, Math.Max(trip.SpeedIn, 5), 10);
            double settle = _settling.At(t, dt, _ride ? trip.Seconds : 3600, _fly && Fly.Squeezes);
            // (From where it went in to the middle; and over the last three seconds to where it comes out.)
            double ends = _ride ? Smooth(0, 3, 3 - (flight.Seconds - t)) : 0;
            Vector3D aside = _ride ? new Way(default, axis).Place(0, trip.WentIn * (1 - settle) * (1 - ends) + _s.OutOff(trip) * ends) * -1 : default;
            Vector3D middle = centre + aside;
            Drawn = new Way(middle, axis);
            laneLine = Drawn;
            Pivot = centre;
            if (_ride && _s.Rules.TellsCourse && Environment.GetEnvironmentVariable("NOTILT") == null) Tilt = Tilt.Of(trip.Course, t, Flying.Frame(axis));
            Place();
            exitDrawn = flight.Exit(t);
            (EntranceZ, ExitZ) = (flight.Entrance(t), exitDrawn);
            left = _ride ? flight.Seconds - t : double.NaN;
            double wanted = t < flight.Seconds / 2 ? _s.R : _s.R2;
            Wide += (wanted - Wide) * (1 - Math.Exp(-dt * 2.5));
            EyesIn = EyeZ > EntranceZ && EyeZ < ExitZ;
        }
        else
        {
            Drawn = _s.Out;
            Place();
            Wide = _s.R2;
            bool behind = EyeZ < 0 && EyeZ > -(500 + 4 * _s.R2 + _s.DeepOut + 2 * Me.Half);
            bool emerging = now < _passingUntil;
            if (_ride && _riding)
            {
                if (behind) { EyesIn = true; _outSince = double.NaN; }
                else
                {
                    if (double.IsNaN(_outSince)) _outSince = now;
                    if (!(now - _leftAt < 30 && (emerging || now - _outSince < 1))) _riding = false;
                }
                if (now - _leftAt > 30) (_riding, EyesIn) = (false, false);
            }
            // The far sky over the exit's hole (FarCover), with what was told to it a frame ago.
            double clear = _s.DeepOut / _s.R2;
            if (EyesIn) SkyCover = (1 - Smooth(0, 1, (now - _leftAt) / 0.9)) * Smooth(0.04 * clear, 0.4 * clear, -EyeZ / _s.R2);
        }
        if (_ride && _riding) _ownExit = true;
        else if (_ownExit && !(_fly && Fly.HoldsExit) && !(now < _passingUntil)) _ownExit = false;
        Aboard = _riding && (_boarding || _ride);
        OwnExit = Leg == Leg.After && (_riding && _ride || _ownExit && (_fly && Fly.HoldsExit || now < _passingUntil));
        double spared = Fly.Spared is > 0 and var reach ? Math.Max(0, reach - eyeOff.Z) : 0;
        SkyFrom = _fly ? TunnelRouteSpares(spared, _s.R2) * Course.Mist(_s.R2) : 0;

        if (!_fly) return;
        // ShipsFlyOn.Find
        bool inside = Fly.Mine == Leg.Lane || me.Lane >= 0, on = inside || Fly.Mine == Leg.After && (_riding || Fly.Any);
        bool finds = Aboard && Leg == Leg.Before;
        if (!inside)
        {
            double along = _s.In.Along(me.At);
            finds |= Math.Abs(along) < 2000 && _s.In.Aside(me.At).Length() < 3 * _s.R && Leg != Leg.After;
        }
        if (_passage && !on && !finds) { _passage = _passageTrip = false; Fly.Forget(); _lookedAt = double.NegativeInfinity; }
        _passage |= finds || Aboard;
        EverPassage |= _passage;
        if (!_passage) return;
        _passageTrip |= _ride;
        Craft mine2 = _tripOf ?? Me;
        Way? exit = _passageTrip && _exitKnown ? _s.Out : null;
        Way line = me.Lane >= 0 ? laneLine!.Value : Fly.Mine == Leg.Before ? _s.In : exit ?? _s.In;
        Seen = new Onlooker(me, line)
        {
            Entrance = _s.In, Radius = _s.R, Wide = Leg == Leg.Lane ? Wide : Fly.Mine == Leg.After && _passageTrip ? _s.R2 : _s.R, Gate = _s.Gate,
            Aboard = Aboard, EyesIn = EyesIn, Exit = exit, ExitRadius = _passageTrip ? _s.R2 : _s.R, ExitDrawn = exitDrawn, EntranceDrawn = Leg == Leg.Lane && _ride ? EntranceZ : double.NaN, Sway = Tilt, Pivot = Pivot,
            Seconds = _passageTrip ? mine2.Seconds : double.NaN, Left = left, SpeedOut = _passageTrip ? mine2.SpeedOut : 100, Ahead = _passageTrip ? mine2.Half + _s.DeepOut : 0, Place = _passageTrip && _s.Rules.KeepsPlaces ? _s.OutOff(mine2) : null,
            Tunnel = _passageTrip && _s.Rules.TellsCourse ? mine2.SpeedIn - mine2.Course.SpeedIn : null,
        };
        var others = new List<(Craft, Sighted)>();
        // (ShipsAbout.Look: who is about is looked for four times a second only, and whoever is drawn elsewhere is kept.)
        if (now - _lookedAt >= 0.25)
        {
            _lookedAt = now;
            _about = _s.Ships.Where(c => True(c) is { } o && (About(o.Seen.At, exit) || Fly.Ship(c)?.Carried == true)).ToHashSet();
        }
        foreach (Craft c in _about)
            if (c != Me && True(c) is { } o) others.Add((c, o.Seen with { Turn = o.Turn }));
        Fly.Step(now, Me, Seen, others);
        // (ShipsFlyOn.Step :75, :110: whoever is gone from this game is told after the step.)
        if (Environment.GetEnvironmentVariable("NOGONE") == null) _dead.ForEach(Fly.Gone);
        _dead.Clear();

        void Place()
        {
            Self = Drawn.Along(me.At);
            EyeAt = me.At + Drawn.Axis * eyeOff.Z + Vector3D.Transform(new Vector3D(eyeOff.X, eyeOff.Y, 0), Flying.Frame(Drawn.Axis));
            if (Leg == Leg.Lane && !Tilt.IsNone) EyeZ = Drawn.Along(Tilt.Swayed(Pivot, EyeAt)); else EyeZ = Drawn.Along(EyeAt);
        }
    }

    private static double TunnelRouteSpares(double ahead, double radius) => ahead > 0 ? Math.Ceiling(Math.Min(1, Math.Sqrt(ahead * ahead + radius * radius) / Course.Mist(radius)) * 127) / 127 : 0;
    private bool About(Vector3D at, Way? exit) => TransitLanes.LaneAt(at) >= 0 || (at - _s.In.Middle).LengthSquared() < 25e6 || exit is { } e && (at - e.Middle).LengthSquared() < 25e6;
    public static double Smooth(double a, double b, double x) { double k = Math.Clamp((x - a) / (b - a), 0, 1); return k * k * (3 - 2 * k); }

    /// <summary>Where it is drawn, how it stands, and whether that is away from its place. Null: not in this game.</summary>
    public (Vector3D At, Quaternion Turn, bool Carried, Sighted True)? Where(Craft c)
    {
        if (True(c) is not { } t) return null;
        if (_fly && _passage && Fly.Of(c) is { } p && p.For(t.Seen.At) is { } carry) return (carry.Of(t.Seen.At), Quaternion.Normalize(carry.Turn * t.Turn), true, t.Seen);
        return (t.Seen.At, t.Turn, false, t.Seen);
    }

    /// <summary>How much of what stands at a spot gets to the eye, 0 to 1, after WormholePixel.hlsl; below 0: a ring's edge or a wall is in the way, and rightly.</summary>
    public double Clear(Vector3D spot, bool masked)
    {
        Vector3D eye = EyeAt;
        if (Leg == Leg.Lane && !Tilt.IsNone) (eye, spot) = (Tilt.Swayed(Pivot, eye), Tilt.Swayed(Pivot, spot));
        double ze = Drawn.Along(eye), z = Drawn.Along(spot), far = (spot - eye).Length(), r = Wide, deep = Doorway.Deep(r), mist = Course.Mist(r), pocket = deep + 3.5 * r;
        Vector3D ae = Drawn.Aside(eye), a = Drawn.Aside(spot);
        bool Hole(double plane, double wide) => (ae + (a - ae) * ((plane - ze) / (z - ze))).Length() < wide;
        double veil = 1 - Smooth(0.6 * mist, mist, far);
        double Own(double depth) => _fly ? masked ? 1 - Smooth(0.85 * pocket, pocket, depth) : veil : depth < pocket ? 1 : 0;
        double In(double depth) => 1 - Smooth(0.3 * deep, deep, depth);
        switch (Leg)
        {
            case Leg.Before:
                if (ze < 0 || !EyesIn) return z <= 0 || ze > 0 ? 1 : !Hole(0, 0.97 * r) ? -1 : Aboard ? Math.Max(Own(z), In(z)) : In(z);
                return z >= 0 ? a.Length() > 1.02 * r ? -1 : veil : !Hole(0, 0.95 * r) ? -1 : far < mist ? 1 : 0;
            case Leg.Lane:
                if (ze < EntranceZ) return z < EntranceZ ? 1 : Hole(EntranceZ, r) ? In(z - EntranceZ) : -1;
                if (ze > ExitZ) return z > ExitZ ? 1 : -1;
                return z < EntranceZ ? !Hole(EntranceZ, 0.95 * r) ? -1 : far < mist ? 1 : 0 : z > ExitZ ? !Hole(ExitZ, 0.95 * r) ? -1 : far < mist ? 1 : 0 : a.Length() > 1.02 * r ? -1 : veil;
            default:
                if (ze < 0 && EyesIn) return z < 0 ? a.Length() > 1.02 * r ? -1 : veil : Hole(0, 0.95 * r) ? far <= SkyFrom ? 1 : 1 - SkyCover : -1;
                return z >= 0 || ze < 0 ? 1 : !Hole(0, 0.97 * r) ? -1 : OwnExit ? Math.Max(Own(-z), In(-z)) : In(-z);
        }
    }
}
