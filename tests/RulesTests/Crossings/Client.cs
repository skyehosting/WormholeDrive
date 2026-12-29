using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>How a ship is seen in a frame.</summary>
/// <param name="There">It is drawn somewhere in the player's own place (outside, lane, outside again).</param>
/// <param name="At">Its middle against the player's own ship: across, up, ahead, in the ship's own tunnel's directions.</param>
/// <param name="Share">How much of it is let through, 0 to 1 (the sums of WormholePixel.hlsl).</param>
/// <param name="Near">Its nearer end from the eye, ahead positive.</param>
/// <param name="Off">How far it is drawn from where it is; NaN where it isn't in the player's place.</param>
/// <param name="Line">Its place across and up from the tunnel's middle line as drawn, and along that line.</param>
/// <param name="Rim">It is hidden only for being as deep in there as one can see at all.</param>
/// <param name="Told">How fast the ship itself flies against the player's own, by the server's word: across, up, ahead; and <paramref name="Against"/> the opening.</param>
readonly record struct Look(bool There, Vector3D At, double Share, double Near, double Off, bool Carried, bool Together, string How, Vector3D Line, bool Rim, bool Inside, Vector3D Told, Vector3D Against, Quaternion Turn = default);

/// <summary>
/// One player's game: takes in what comes from the server, draws the tunnel as RideView does (only its middle line and its two ends are
/// needed here) and has the rules say where the others are drawn.
/// </summary>
sealed class Client
{
    private readonly Crossing _world;
    private readonly Wire _wire;
    private readonly double _late, _news;
    private readonly bool _fly;
    private double _laneSince = double.NaN, _outSince = double.NaN, _passingUntil = double.NegativeInfinity, _eyeOutAt = double.NaN;
    private int _heard;
    private readonly Settling _settling = new();
    private bool _over, _own = true, _exitOwn;
    private Leg _leg = Leg.Before;
    private Onlooker? _me;
    private double _self, _now, _eye = double.NaN, _spared, _wide, _wideAt = double.NaN;

    public Traveller Me { get; }
    public Crossing World => _world;
    public double FromMiddle { get; }
    public FlyOn<Traveller> Fly { get; } = new();
    public List<string> Log { get; } = [];
    public IReadOnlyDictionary<Traveller, Sighted> Newest => _wire.Newest;
    /// <summary>The far sky laid over the exit's hole just after the let-out (FarCover) begins behind the ships that fly out ahead: the change to the shader this design asks for.</summary>
    public bool SkyLeavesShips { get; init; } = true;
    /// <summary>
    /// Something solid stands behind the openings, so that they are masked: then those aboard see no further into their own than the mask leaves room. Else they see
    /// as far in as they do from within (the other change to the shader this design asks for).
    /// </summary>
    public bool Masked { get; init; }
    /// <summary>Far ships leave this game altogether: then there is nothing to draw for a while, as today.</summary>
    public bool Streams { get; }
    public Leg Leg => _leg;
    /// <summary>How wide the tunnel is drawn (RideView.Wide), or the opening the player is at.</summary>
    public double Wide => _wide;
    /// <summary>In this frame the player's eyes pass an opening: from now on the whole tunnel is before them, and no longer only what is seen through its hole.</summary>
    public bool Opens { get; private set; }
    public Onlooker? Seen => _me;

    public Client(Crossing world, Traveller me, double fromMiddle, Net net, int seed, bool fly = true)
    {
        (_world, Me, FromMiddle, _fly, _late, _news, Streams) = (world, me, fromMiddle, fly, net.Delay + (net.Local ? 0 : Crossing.Usual), net.News, !double.IsPositiveInfinity(net.Sees));
        _wire = new Wire(net, seed);
        Fly.Tells += (s, what) => Log.Add($"{_now,8:0.00} {me.Name} sees {s.Name}: {what}");
    }

    public void Sample() => _wire.Send(_world, Me, _world.Ships.Contains(Me) ? _world.Ships : _world.Ships.Append(Me));

    /// <summary>Only from then on is this player in the game at all.</summary>
    public double JoinsAt { get; init; } = double.NegativeInfinity;

    public void Frame(double now)
    {
        _now = now;
        _wire.Take(now);
        if (!_wire.Newest.TryGetValue(Me, out Sighted self) || now < JoinsAt)
            return;
        Hear(now);
        Leg leg = self.Lane >= 0 ? Leg.Lane : _leg == Leg.Lane || Me.Where == Stretch.Exit && double.IsNaN(Me.TakenAt) ? Leg.After : _leg;
        if (leg != _leg)
        {
            if (leg == Leg.Lane) _laneSince = now < JoinsAt + 0.1 ? Me.TakenAt + _late : now; else _outSince = now; // (who comes in later is told how far the trip is)
            _leg = leg;
        }
        bool told = leg != Leg.Before && now - _laneSince >= _news;
        double t = now - _laneSince, r = _world.Radius, r2 = _world.RadiusOut;
        // (RideView.InLane: in the second half of the trip it becomes as wide as the exit.)
        _wide = leg == Leg.Before || double.IsNaN(_wideAt) && leg == Leg.Lane ? r : leg == Leg.After ? r2 : _wide + ((t < Me.Seconds / 2 ? r : r2) - _wide) * (1 - Math.Exp(-(now - _wideAt) * 2.5));
        double dt = double.IsNaN(_wideAt) ? 0 : now - _wideAt;
        _wideAt = now;
        Way line = leg == Leg.Before ? _world.Entrance : leg == Leg.Lane ? new Way(TransitLanes.PositionOf(self.Lane), _world.Entrance.Axis) : _world.Exit;
        double settle = leg == Leg.Lane ? _settling.At(t, dt, told ? Me.Seconds : 3600, _fly && Fly.Squeezes) : 1;
        // (RideView.InLane: the tunnel drifts from where the ship went in to the middle of it, and in the last seconds to where it comes out.)
        Way drawn = leg == Leg.Lane ? line with { Middle = line.Place(0, PlaceAcross.TunnelFrom(Me.WentIn, _world.OutAside(Me), settle, Me.Seconds - t)) } : line;
        _self = line.Along(self.At);
        double eye = _self + FromMiddle;
        Opens = leg == Leg.Before && _eye < 0 && eye >= 0;
        _eye = eye;
        _me = new Onlooker(self, drawn)
        {
            Entrance = _world.Entrance, Radius = r, Wide = _wide, Aboard = Me.BegunAt + _late <= now, EyesIn = leg == Leg.Lane || leg == Leg.Before && eye > 0 && Me.BegunAt + _late <= now || leg == Leg.After && eye < 0 && told,
            // (Which opening is the exit they only know from the news of their own trip.)
            Exit = told && (_world.Ships.Any(s => !double.IsNaN(s.OutAt)) || leg == Leg.After) ? _world.Exit : null, ExitRadius = r2,
            Seconds = told ? Me.Seconds : double.NaN, Left = told ? Me.Seconds - t : double.NaN, SpeedOut = told ? Me.ExitSpeed : 100, Ahead = told ? _world.AheadOf(Me) : 0, Place = told && _world.KeepsPlaces ? _world.OutAside(Me) : null,
            ExitDrawn = leg == Leg.Lane && Me.Flight is { } f ? f.Exit(t) : double.PositiveInfinity, EntranceDrawn = leg == Leg.Lane && told ? Me.Flight!.Entrance(t) : double.NaN, Gate = _world.Gate,
        };
        _exitOwn = told && (!_over || _own || Fly.HoldsExit);
        // (The tunnel is drawn before the others are placed: with what the last frame said, in 127ths of the mist's distance. TunnelRoute.PackOut.)
        double mist = Course.Mist(r2), reach = Fly.Spared - FromMiddle;
        _spared = _fly && SkyLeavesShips && reach > 0 ? Math.Ceiling(Math.Min(1, Math.Sqrt(reach * reach + r2 * r2) / mist) * 127) / 127 * mist : 0;
        if (_fly)
            Fly.Step(now, Me, _me, _wire.Newest.Where(s => s.Key != Me).Select(s => (s.Key, s.Value)).ToList());
        foreach (Traveller gone in _wire.Gone) // (after the step: the player's own ship may have been moved in this very frame, and the others be gone for that)
            Fly.Gone(gone);
    }

    /// <summary>Which opening counts as the player's own (WormholeClient.Ride :868-:926), from the messages alone.</summary>
    private void Hear(double now)
    {
        while (_heard < _world.ExitPassing.Count && _world.ExitPassing[_heard].At + _late <= now)
        {
            _passingUntil = _world.ExitPassing[_heard].On ? now + 90 : now + 0.7; // (Receive :591-597)
            _heard++;
        }
        if (_leg != Leg.After || double.IsNaN(_laneSince))
            return;
        bool passing = now < _passingUntil;
        if (_self + FromMiddle >= 0 && double.IsNaN(_eyeOutAt))
            _eyeOutAt = now;
        if (!_over)
            _over = !(now - _outSince < 30 && (_self + FromMiddle < 0 || passing || now - _eyeOutAt < 1)); // (RideView.Out :586-594)
        else if (!passing)
            _own = false;
    }

    /// <summary>How a ship is seen in the frame just drawn.</summary>
    public Look Of(Traveller other)
    {
        if (_me is not { } me || !_wire.Newest.TryGetValue(other, out Sighted seen))
            return default;
        Way line = me.Drawn;
        Picture? picture = _fly ? Fly.Of(other) : null;
        Vector3D at = picture?.For(seen.At)?.Of(seen.At) ?? seen.At;
        bool together = (seen.At - me.Self.At).LengthSquared() < 1e10;
        if ((at - me.Self.At).LengthSquared() > 1e8)
            return new Look(false, default, 0, double.NaN, double.NaN, picture != null, together, "not there", default, false, false, default, default);
        double z = line.Along(at), half = other.Hull.HalfLength, eye = _self + FromMiddle, near = Math.Clamp(eye, z - half, z + half);
        Vector3D aside = line.Aside(at), mine = aside - line.Aside(me.Self.At);
        (double share, string how, bool rim, bool inside) = Share(eye, near, z, half);
        // (How far off it is, is told by where both are at one moment: this game may have heard of one of them a step later than of the other.)
        double off = together ? (at - seen.On(me.Self.Stands ? seen.Time : me.Self.Time)).Length() : double.NaN;
        return new Look(true, new Vector3D(mine.X, mine.Y, z - _self), share, near - eye, picture == null ? 0 : off, picture != null, together, how, new Vector3D(aside.X, aside.Y, z), rim, inside, Along(seen.Speed - me.Self.Speed), Along(seen.Speed),
            Quaternion.Normalize(Quaternion.Inverse(Flying.Frame(line.Axis)) * (picture?.For(seen.At) is { } carry ? carry.Turn * seen.Turn : seen.Turn)));

        Vector3D Along(Vector3D v)
        {
            Vector3D across = line.Across(v);
            return new Vector3D(across.X, across.Y, Vector3D.Dot(v, line.Axis));
        }
    }

    /// <summary>How much of a ship the shader lets through (as WormholePixel.hlsl does, with the depth to which those aboard see into their own opening).</summary>
    private (double Share, string How, bool Rim, bool Inside) Share(double eye, double near, double middle, double half)
    {
        double r = _wide, away = Math.Abs(near - eye), deep = Doorway.Deep(r), mist = Course.Mist(r), pocket = deep + 3.5 * r;
        double inTunnel = 1 - Smooth(0.6 * mist, mist, away);
        double Into(double depth) => 1 - Smooth(0.30 * deep, deep, depth);
        double Own(double depth) => !_fly ? depth < pocket ? 1 : 0 : Masked ? 1 - Smooth(0.85 * pocket, pocket, depth) : inTunnel;
        bool Rim(double depth) => (!_fly || Masked) && depth >= 0.85 * pocket;
        switch (_leg)
        {
            case Leg.Before:
                bool inside = middle > 0;
                if (eye < 0)
                    return near <= 0 ? (1, "outside", false, inside) : _me!.Aboard ? (Own(near), "in there, own opening", Rim(near), inside) : (Into(near), "in there, looked at from outside", false, inside);
                return near >= 0 ? (inTunnel, "both in", false, inside) : (1, "outside, through the hole behind", false, inside);
            case Leg.Lane:
                double t = _now - _laneSince, back = _self + Me.Flight!.Entrance(t), front = _self + Me.Flight.Exit(t);
                inside = middle > back && middle < front;
                return near < back ? (1, "past the drawn entrance", false, inside) : near > front ? (away < mist ? 1 : 0, "past the drawn exit", away >= mist, inside) : (inTunnel, "in the lane", false, inside);
            default:
                inside = middle < 0;
                if (eye < 0)
                {
                    double clearAt = deep / r, cover = (1 - Smooth(0, 1, (_now - _outSince) / 0.9)) * Smooth(0.04 * clearAt, 0.4 * clearAt, -eye / r);
                    return near < 0 ? (inTunnel, "both behind the exit", false, inside) : (Math.Min(middle + half - eye, mist) <= _spared ? 1 : 1 - cover, "outside, through the exit's hole", false, inside);
                }
                return near >= 0 ? (1, "outside", false, inside) : _exitOwn ? (Own(-near), "behind the exit, own opening", Rim(-near), inside) : (Into(-near), "behind the exit, looked at from outside", false, inside);
        }
    }

    public static double Smooth(double from, double to, double x)
    {
        double k = Math.Clamp((x - from) / (to - from), 0, 1);
        return k * k * (3 - 2 * k);
    }
}
