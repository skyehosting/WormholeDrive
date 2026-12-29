using Keen.Game2.Client.UI.InGame;
using Keen.Game2.Client.UI.Shared.SystemNotification;
using Keen.VRage.Library.Mathematics;
using WormholeDrive.Game.Effects;
using WormholeDrive.Rules;

namespace WormholeDrive.Game.Client;

/// <summary>What the ride shows this frame besides the tunnel itself.</summary>
/// <param name="Hidden">A mouth not to draw now: the eye is inside of it, and the tunnel shows it from there.</param>
/// <param name="Moved">A mouth to draw where the trip has it now, not where it stands in the world.</param>
/// <param name="Crossed">The eye went through a mouth this very frame.</param>
/// <param name="Cut">The view jumped instead of passing through a mouth: hide it as well as can be.</param>
internal readonly record struct RideFrame(long? Hidden, (long Id, Vector3D Centre, double Scale)? Moved, bool Crossed, bool Cut);

/// <summary>
/// One player's way through a wormhole, from the moment their ship is about to go in until their eyes are out again. Goes by
/// where the player's view is, not their ship: the world changes round them exactly as their own eyes pass a mouth, seated,
/// standing, floating or looking from outside, and while the view is in a lane there is always a tunnel round it.
/// </summary>
internal sealed class RideView : IDisposable
{
    private const double Roomy = 0.72; // the view stays within this share of the tunnel's width, clear of its clouds

    private TunnelView _tunnel;
    private FieldMaterial _material;
    private FieldMaterial? _darkMaterial;
    private readonly FarSkyMaterial? _farSky; // the tunnel's material with the sky beyond its exit in it, once that is known
    private readonly SoundBoard _sounds;
    private readonly InGameUI? _ui;
    private readonly float _volume, _exitFade;
    private BoardingNews? _boarding;
    private RideNews? _ride;
    private Flight? _flight;
    private double _inLaneSince = double.NaN, _leftLaneAt = double.NaN, _crossedAt, _radius, _lastAlong, _speed, _lastTime = double.NaN;
    private int _lane = -1;
    private Vector3D _axis, _aside, _place; // (_aside: of the entrance's middle, from the ship; _place: of the ship, from the exit's)
    private bool _through, _over, _awoke;
    private double _toldAt = double.NaN, _awaySince = double.NaN;
    private SoundBoard.Voice? _drone;
    private NotificationViewModel? _toast;
    private IDisposable? _toastShown;
    private double _toastAt = double.NegativeInfinity, _askedAt = double.NegativeInfinity;

    /// <summary>Through the dark passage.</summary>
    public bool Dark { get; private set; }

    private void Darken(bool dark)
    {
        if (dark == Dark)
            return;
        Dark = dark;
        _tunnel.Dispose();
        _tunnel = new TunnelView(dark && _darkMaterial != null ? _darkMaterial : _material);
    }

    /// <param name="farSky">Makes the tunnel's material, plain or dark, with the sky beyond the exit turned in (Rules/FarSky.cs); null if it can't. Without it the exit stays light until the ship is out.</param>
    public RideView(FieldMaterial material, SoundBoard sounds, InGameUI? ui, float volume, FieldMaterial? dark = null, float exitFade = 0.9f, Func<bool, Quaternion, FieldMaterial?>? farSky = null)
    {
        (_material, _darkMaterial) = (material, dark);
        _tunnel = new TunnelView(material);
        _farSky = farSky == null ? null : new FarSkyMaterial(farSky);
        _sounds = sounds;
        _ui = ui;
        _volume = volume;
        _exitFade = exitFade;
    }

    /// <summary>The settings changed: the tunnel is made again with the new material.</summary>
    public void Use(FieldMaterial material, FieldMaterial? dark = null)
    {
        (_material, _darkMaterial) = (material, dark);
        _tunnel.Dispose();
        _tunnel = new TunnelView(Dark && dark != null ? dark : material);
        _farSky?.Forget(); // (only now that no tunnel is drawn with it)
    }

    /// <summary>
    /// In the lane the tunnel shows the sky beyond its exit, turned as the view will be once the ship is out, as soon as that exit is
    /// known (Rules/FarSky.cs). Out in the world it keeps that material: what it shows there is the sky that really is round the view.
    /// </summary>
    private void DressForTheExit(Func<long, MouthView?> mouths) =>
        _farSky?.Dress(_tunnel, Dark && _darkMaterial != null ? _darkMaterial : _material, Dark,
            _ride is { } ride && mouths(ride.Exit) is { } exit ? FarSky.Turn(ride.Axis, exit.Axis) : null);

    /// <summary>Told of the next wormhole while still coming out of this one: for the ride that follows.</summary>
    public BoardingNews? Next { get; private set; }

    public void Board(BoardingNews news)
    {
        if (!double.IsNaN(_leftLaneAt))
        {
            Next = news.On ? news : null;
            return;
        }
        if (news.On)
        {
            _boarding = news;
            Darken(news.Behind != null);
        }
        else if (_boarding?.Mouth == news.Mouth && double.IsNaN(_inLaneSince))
            (_boarding, _over) = (null, true);
    }

    public void Begin(RideNews ride)
    {
        _ride = ride;
        _wokeExitAt = double.NaN;
        Darken(ride.Dark);
        _flight = new Flight(ride.Seconds, ride.Radius, ride.From is var f ? -Vector3D.Dot(f, Vector3D.Normalize(ride.Axis)) : 0, ride.Ahead, ride.SpeedIn, ride.SpeedOut);
    }

    /// <summary>Whether the player's own ship goes through this mouth on this trip: they see it clearly in there.
    /// Not a station gate it comes out of: there it is put wholly in front, never inside.</summary>
    public bool Uses(long mouth) => _boarding?.Mouth == mouth || _ride is { } ride && (ride.Entrance == mouth || ride.Exit == mouth && ride.Ahead > 0);

    /// <summary>The opening it goes in by, or went in by, as far as the server has said; and the way through it where that is from behind.</summary>
    public long? WayIn => _boarding?.Mouth ?? _ride?.Entrance;
    public Vector3D? FromBehind => _boarding?.Behind is { } behind ? (Vector3D)behind : null;

    /// <summary>The trip, once it is told of.</summary>
    public RideNews? Trip => _ride;

    /// <summary>In the lane, where the ships fly the tunnel's bends: its middle, as it is drawn this frame. Else null: it is straight, or only looks as if it wound.</summary>
    public BentWay? Bends { get; private set; }

    /// <summary>
    /// In the lane, what the others are placed by (<see cref="ShipsFlyOn"/>): the tunnel's middle line, as it is drawn but for its sway; how far ahead of
    /// the ship its two ends are (the entrance: NaN before the trip is told of, and below 0); how long the trip still lasts (NaN likewise); and how the
    /// tunnel sways round the ship just now, about which spot. Null out of it.
    /// </summary>
    public (Way Line, double Entrance, double Exit, double Left, Tilt Sway, Vector3D Pivot)? InLaneNow { get; private set; }

    /// <summary>Set each frame: another ship is beside the player's and has no room there yet, so the tunnel doesn't settle round the player's (<see cref="Settling"/>).</summary>
    public bool Waits { get; set; }
    private readonly Settling _settling = new();

    /// <summary>Set each frame: how far ahead of the view those reach who flew out of the exit before it and are in sight: the sky that is laid over the opening as the ship comes out begins behind them. 0: nobody.</summary>
    public double Spared { get; set; }

    /// <summary>The ship's exit it will be, or is, coming out of; not a station gate's.</summary>
    public long? ExitMouth => _ride is { Ahead: > 0 } ride ? ride.Exit : null;

    /// <summary>Its tunnel was shut, and the ship is out through an opening of its own: whoever was with it in there has come out elsewhere.</summary>
    public bool OutAlone => _ride is { Shut: true } && !double.IsNaN(_leftLaneAt);

    /// <summary>Set each frame: whether the player's eyes are inside a ship.</summary>
    public bool Indoors { get; set; }

    /// <summary>Set each frame: whether the view is out in the world still, where solid things may stand behind the tunnel: it has to be masked (WormholePixel.hlsl, PASS_UNLIT).</summary>
    public bool Masked { get; set; }

    /// <summary>
    /// Set each frame: everything solid on the tunnel's own side of the opening is out of the picture (<see cref="FarSide"/>), so only
    /// what is seen out of its open end needs the mask, and that as close as it can stand.
    /// </summary>
    public bool OutsideOnly { get; set; }

    /// <summary>What the tunnel was last shown with, to say again once the frame's hiding is known.</summary>
    private (Vector3D At, Vector3D Axis, float Size, uint State) _shown;

    /// <summary>
    /// Once this frame's hiding is known, after the tunnel was drawn with last frame's: says it again if that changed, so that not for a
    /// single frame is the tunnel masked where nothing is left behind it, nor left unmasked where something is.
    /// </summary>
    public void Remask(bool outsideOnly)
    {
        OutsideOnly = outsideOnly;
        if (!_tunnel.Shown)
            return;
        float size = TunnelRoute.Remask(_shown.Size, outsideOnly);
        if (size != _shown.Size)
            Show(_shown.At, _shown.Axis, size, _shown.State);
    }

    private void Show(Vector3D at, Vector3D axis, float size, uint state)
    {
        _shown = (at, axis, size, state);
        if (_tilt.IsNone)
            _tunnel.Show(at, axis, size, state, runsOn: _runsOn.Told, begins: _ride?.Begins ?? 0);
        else
            _tunnel.Show(Drawn(at), axis, size, state, Quaternion.Inverse(_tilt.Turn), _runsOn.Told, _ride?.Begins ?? 0);
    }

    /// <summary>Set each frame: what the picture's own clock says (<see cref="PictureClock"/>); not a number where that isn't known.</summary>
    public double PictureTime { get; set; } = double.NaN;
    private readonly RunOn _runsOn = new();

    // A ship held steady in its lane (RideNews.Still: no sway, no lean): the ride is worked out as if it swayed and leant as ships otherwise do, from where the
    // view would be then, and the tunnel drawn the other way round about the ship's middle (Rules/Tilt.cs). Walls, drains, bridges, gas, the
    // sky beyond the exit and the mouths' hum then stand to the ship exactly as they would to one that swayed. None out of the lane.
    // (And none in the Citizen style: its way winds, and leans into each turn as it does. Two leans that know nothing of one another would rock.)
    private Tilt _tilt = Tilt.None, _tiltShown = Tilt.None, _tiltFrom = Tilt.None;
    private Vector3D _pivot;
    private double _tiltSince = double.NegativeInfinity;
    private (long Trip, bool Citizen) _tiltOf = (-1, false);

    /// <summary>Where something worked out round the swaying ship is drawn round the steady one.</summary>
    private Vector3D Drawn(Vector3D at) => _tilt.IsNone ? at : _tilt.Still(_pivot, at);

    /// <summary>
    /// This frame's sway and lean for a ship held steady, about <paramref name="pivot"/>, the middle of everything that travels; and where the view
    /// would be had the ship swayed. Another trip's (crossing over to another ship in the tunnel), and another style's, is eased into.
    /// </summary>
    private Vector3D Tilting(double now, double t, Vector3D pivot, Vector3D eye)
    {
        Tilt wanted = _ride is { Still: { } course } && !_material.Citizen ? Tilt.Of(course, t, Flying.Frame(_axis)) : Tilt.None;
        (long Trip, bool) of = (_ride?.Id ?? -1, _material.Citizen);
        if (of != _tiltOf)
            (_tiltFrom, _tiltSince, _tiltOf) = (_tiltShown, _tiltOf.Trip < 0 ? double.NegativeInfinity : now, of); // (the first trip told of: as it is at once)
        double k = Math.Clamp((now - _tiltSince) / 1.5, 0, 1);
        (_tilt, _pivot) = (Tilt.Between(_tiltFrom, wanted, k * k * (3 - 2 * k)), pivot);
        _tiltShown = _tilt;
        return _tilt.Swayed(pivot, eye);
    }

    /// <summary>The player's view is in the tunnel: from the entrance's opening to the exit's.</summary>
    public bool InTunnel => _tunnel.Shown;

    /// <summary>
    /// Whether the player is inside the wormhole now, for the markers on their screen (<see cref="Markers"/>): from the moment the
    /// first of their view and their own place (the seat they sit in, or themself on foot) is through the entrance's horizon, all
    /// through the lane, until the first of the two is through the exit's. Where their own place isn't known, by the view alone.
    /// </summary>
    public bool Inside { get; private set; }

    private Vector3D? _own;

    /// <summary>The tunnel is left out of the picture for now (the benchmark).</summary>
    public bool Paused { get; set; }

    /// <summary>How wide the tunnel round the view is now, as a radius: wider than its opening where the view is far off to the side.</summary>
    public double Wide => _radius;

    /// <summary>The player's eyes are in the tunnel: 0 outside, 1 at full speed.</summary>
    public double Rush { get; private set; }

    /// <summary>How the ship is lit, while its viewer is in the tunnel: how much daylight still reaches it.</summary>
    public double? Lit { get; private set; }
    /// <summary>The way of travel through the tunnel, as it is drawn round the view.</summary>
    public Vector3D Way => _tilt.IsNone ? _axis : _tilt.StillWay(_axis);

    private static double Daylight(double toEnd, double radius) => 1 - Math.Clamp(Math.Abs(toEnd) / (3 * radius), 0, 1);

    /// <summary>Set when the player's view is in a lane and nobody has said what trip it is: the server is to be asked.</summary>
    public int? Asking { get; private set; }

    // Where the trip's own two mouths are heard from this frame (HeardAt).
    private (long Id, Vector3D At)? _heardIn, _heardOut;

    /// <summary>
    /// Where a mouth of this trip is to be heard from while the view is in its lane: where the tunnel's end is drawn, not where the
    /// mouth stands in the world, a world away from there. So the entrance's hum falls away behind as its end does and the exit's swells
    /// as its end comes up, and neither stops dead or starts from nothing as the ship is moved. Null for any other mouth, or out of the lane.
    /// </summary>
    public Vector3D? HeardAt(long mouth) => _heardIn is { } a && a.Id == mouth ? a.At : _heardOut is { } b && b.Id == mouth ? b.At : null;

    /// <param name="eye">Where the player's view is.</param>
    /// <param name="mouths">The mouths this game knows.</param>
    /// <param name="frame">What else to show.</param>
    /// <param name="ship">The leading ship of the trip, as it is now: it moves in its lane, and the tunnel is measured from it.</param>
    /// <param name="own">The player's own place: the seat they sit in, or themself on foot. Null where there is none.</param>
    /// <returns>False once the player is out and there is nothing more to show.</returns>
    public bool Tick(double now, Vector3D eye, Func<long, MouthView?> mouths, out RideFrame frame, Pose? ship = null, Vector3D? own = null)
    {
        (_ship, _own) = (ship, own);
        _tilt = Tilt.None; // (only in the lane, InLane)
        Inside = false; // (each stretch below says whether the player is in)
        InLaneNow = null;
        Bends = null;
        _tunnel.Paused = Paused;
        double seconds = double.IsNaN(_lastTime) ? 0 : Math.Clamp(now - _lastTime, 0, 0.5);
        _lastTime = now;
        Asking = null;
        Lit = null;
        (_heardIn, _heardOut) = (null, null);
        double rush = Rush;
        Rush = 0;
        int lane = TransitLanes.LaneAt(eye);
        if (lane >= 0)
        {
            frame = InLane(now, seconds, lane, eye, mouths);
            Inside = true; // whatever is drawn round the view: from out here every marker would point the wrong way
            // It builds up as the entrance falls away and dies down as the exit comes.
            double left = _ride is { } r ? r.Seconds - (now - _inLaneSince) : 99;
            if (_tunnel.Shown)
                Rush = Math.Min(Math.Min(1, rush + seconds / 1.2), Math.Clamp(left / 0.8, 0.25, 1));
            Tell(now);
            return true;
        }
        if (!double.IsNaN(_inLaneSince))
        {
            bool still = Leaving(now, eye, mouths, out frame);
            if (_tunnel.Shown)
                Rush = Math.Max(0, Math.Min(0.35, rush - seconds / 2));
            return still;
        }
        bool going = Entering(now, eye, mouths, out frame);
        if (_tunnel.Shown)
            Rush = Math.Min(0.35, rush + seconds / 3);
        return going;
    }

    /// <summary>The ship is still flying in for real. Its bow, and whoever sits there, is in the tunnel before the rest of it.</summary>
    private bool Entering(double now, Vector3D eye, Func<long, MouthView?> mouths, out RideFrame frame)
    {
        frame = default;
        if (_over || _boarding is not { } going || mouths(going.Mouth) is not { } mouth)
        {
            // Told of a ride but not in its lane yet: any moment now.
            _tunnel.Hide();
            if (double.IsNaN(_toldAt))
                _toldAt = now;
            return !_over && now - _toldAt < 10;
        }
        Vector3D way = going.Behind is { } behind1 ? (Vector3D)behind1 : mouth.Axis;
        double depth = Vector3D.Dot(eye - mouth.Stands, way);
        double off = (eye - mouth.Stands - way * depth).Length();
        bool through = Through(depth, off, going.HalfLength, mouth.Radius);
        // The player is in as soon as the first of their view and their own place is through (or already taken into the lane).
        Inside = through || _own is { } own && (TransitLanes.LaneAt(own) >= 0
            || Through(Vector3D.Dot(own - mouth.Stands, way), Aside(own - mouth.Stands, way), going.HalfLength, mouth.Radius));
        bool crossed = through && !_through;
        if (seconds(now) is { } dt && dt > 0)
            _speed = Math.Clamp((depth - _lastAlong) / dt, 0, 1000);
        (_lastAlong, _lastSeen) = (depth, now);
        (_seenPast, _seenAt, _seenSpeed, _seenFlight) = (depth, now, _speed, null);
        _through = through;
        if (!through)
        {
            _tunnel.Hide();
            _drone?.FadeOut(0.5f);
            _drone = null;
            // Nowhere near the ship's way in any more, however that came: dead and back to life, off the ship, the ship blown up.
            bool near = Math.Abs(depth) < 4 * going.HalfLength + 250 + 2 * mouth.Radius && off < 4 * going.HalfLength + 100 + 3 * mouth.Radius;
            _awaySince = near ? double.NaN : double.IsNaN(_awaySince) ? now : _awaySince;
            return !(now - _awaySince > 3);
        }
        _awaySince = double.NaN;
        _axis = way;
        _radius = Math.Max(mouth.Radius, off / Roomy);
        Drone();
        Lit = Daylight(depth, _radius);
        // An opening that still tears is red, then orange, and so is the tunnel as the eyes pass into it: within a second it is its own.
        // And always before the ship is taken into its lane, where no colour of the opening goes along: the tunnel would turn blue from one
        // frame to the next. That happens once the stern is Doorway.Deep in, so eyes anywhere aboard are further in than that by then.
        if (crossed)
            _enteredAt = now;
        double settled = Math.Max(Math.Clamp(now - _enteredAt, 0, 1), Math.Clamp(depth / (0.7 * Doorway.Deep(mouth.Radius)), 0, 1));
        double stage = mouth.Stage + (1 - mouth.Stage) * settled;
        Draw(mouth.Stands, TunnelAnchor.Entrance, 0, TunnelRoute.PackRipple(mouth.TouchedFor is { } touched ? Wake.Lasting(touched) : null) | (stage == 1 ? 0 : TunnelRoute.PackStage(stage, mouth.Seed)), 0, 0, tinted: stage != 1);
        frame = new RideFrame(going.Mouth, null, crossed, false);
        return true;
    }

    private double _enteredAt = double.NegativeInfinity;
    private double _lastSeen = double.NaN;
    private double? seconds(double now) => double.IsNaN(_lastSeen) ? null : now - _lastSeen;

    /// <summary>Through an entrance's opening and within reach of the tunnel behind it, by how deep past it and how far off its axis.</summary>
    private static bool Through(double depth, double off, double half, double radius) =>
        depth > 0 && depth < 4 * half + 200 + Doorway.Deep(radius) && off < 3 * radius;

    /// <summary>Still behind an exit's opening and within reach of the tunnel there.</summary>
    private bool Behind(double depth, double off, MouthView exit, double wide) =>
        depth < 0 && depth > -(Math.Max(0, -_lastAlong) + 500 + 4 * exit.Radius + Doorway.Deep(exit.Radius)) && off < 3 * wide;

    /// <summary>How far a spot is off the line through a mouth's middle, the way through it.</summary>
    private static double Aside(Vector3D fromMiddle, Vector3D way) => (fromMiddle - way * Vector3D.Dot(fromMiddle, way)).Length();

    // How the view last stood to the end of the tunnel it came in by. As the ship is moved, the game may show it a step further on or
    // back, and the server's word on where it went in may come a moment after the ship: either would be a jolt. So the tunnel goes on
    // from where it was, and slides into its true place.
    private double _seenPast, _seenAt = double.NaN, _seenSpeed, _slip, _slipAt = double.NegativeInfinity;
    private Flight? _seenFlight;

    // Crossing over to another ship in the tunnel changes when the trip ends, and nothing else the player sees: all in there fly the
    // same way, each at their own place on it, so what the tunnel flies past goes on where it was (_easing), and so does its gas.
    private long _tripSeen = -1;
    private int _route;
    private double _pathOn, _gasOn, _gasSince = double.NegativeInfinity, _gasSeen = double.NaN;
    private bool _changed;
    private readonly EaseOver _easing = new();

    /// <param name="past">How far past the entrance the view is by the sums.</param>
    /// <returns>How much further the entrance is to be drawn.</returns>
    private double Slip(double now, Flight flight, double past)
    {
        if (!ReferenceEquals(flight, _seenFlight) && !double.IsNaN(_seenAt) && now - _seenAt < 0.5)
        {
            double off = _seenPast + _seenSpeed * (now - _seenAt) - past;
            (_slip, _slipAt) = (Math.Abs(off) < 80 ? off : 0, now);
        }
        double k = Math.Clamp((now - _slipAt) / 1.2, 0, 1), slip = _slip * (1 - k * k * (3 - 2 * k));
        (_seenFlight, _seenPast, _seenAt) = (flight, past + slip, now);
        return slip;
    }

    private RideFrame InLane(double now, double seconds, int lane, Vector3D eye, Func<long, MouthView?> mouths)
    {
        if (_lane != lane)
        {
            // Just taken in (or straight from one lane into another).
            bool known = _ride?.Lane == lane;
            (_lane, _inLaneSince) = (lane, now);
            _settling.Forget();
            if (_lane >= 0 && !known)
                (_ride, _flight) = (null, null);
            _crossedAt = 0;
            _awoke = !_through && _boarding == null;
            if (_awoke)
            {
                // Came to in here (rejoined, or came back to life aboard): nothing was crossed, and it is long behind.
                _through = true;
                _inLaneSince = now - 60;
            }
        }
        double t = now - _inLaneSince;
        bool shut = false; // (in this very frame its end is another, and near: what lay ahead in the tunnel is gone, and a flash hides it)
        if (_ride is { } told && told.Lane == lane)
        {
            if (_awoke)
            {
                _awoke = false;
                _inLaneSince = now - told.Age;
                t = told.Age;
            }
            if (_tripSeen != told.Id)
            {
                if (told.Changed && _tripSeen >= 0)
                {
                    _pathOn += t - told.Age; // (from a server older than the shared way: this ship's own goes on)
                    _inLaneSince = now - told.Age;
                    t = told.Age;
                    (_changed, _crossedAt, shut) = (true, 0, told.Shut);
                }
                else
                {
                    (_route, _pathOn) = (told.Way, 0);
                    _easing.Forget();
                }
                if (told.Begins is { } begins)
                    (_route, _pathOn) = (told.Way, begins / TunnelRoute.Speed);
                _tripSeen = told.Id;
            }
            _axis = Vector3D.Normalize(told.Axis);
            _aside = (Vector3D)told.From - _axis * Vector3D.Dot(told.From, _axis);
            _place = told.Place is { } place ? Vector3D.Transform((Vector3D)place, Flying.Frame(_axis)) : Vector3D.Zero;
        }
        else
        {
            if (now - _askedAt > 1.5 && (_awoke || t > 0.5))
            {
                _askedAt = now;
                Asking = lane;
            }
            _ride = null;
            if (_axis.LengthSquared() < 0.5)
                _axis = new Vector3D(0, 0, -1);
            _flight ??= new Flight(3600, Math.Max(_radius, 30), _boarding is { } b ? b.HalfLength + Doorway.Deep(mouths(b.Mouth)?.Radius ?? _radius) : 0, 0, Math.Max(_speed, 5), 10);
        }
        Flight flight = _flight!;
        // The tunnel drifts from where the ship went in to the middle of it, and in the last seconds to where it comes out.
        double settled = _settling.At(t, seconds, flight.Seconds, Waits);
        Vector3D centre = Middle(lane);
        eye = Tilting(now, t, centre, eye);
        Vector3D middle = centre + PlaceAcross.TunnelFrom(-_aside, _place, settled, flight.Seconds - t);
        double along = Vector3D.Dot(eye - middle, _axis), off = (eye - middle - _axis * along).Length();
        double entrance = flight.Entrance(t), exit = flight.Exit(t);
        double slip = Slip(now, flight, along - entrance);
        entrance -= slip;
        InLaneNow = _ride == null ? (new Way(middle, _axis), double.NaN, exit, double.NaN, _tilt, _pivot) : (new Way(middle, _axis), entrance, exit, flight.Seconds - t, _tilt, _pivot);

        MouthView? way_in = _ride is { } r1 ? mouths(r1.Entrance) : _boarding is { } b1 ? mouths(b1.Mouth) : null;
        double mouthIn = _ride?.Radius ?? way_in?.Radius ?? 60, mouthOut = _ride?.ExitRadius ?? mouthIn;
        if (_radius <= 0)
            _radius = mouthIn;
        double wanted = Math.Max(t < flight.Seconds / 2 ? mouthIn : mouthOut, off / Roomy);
        _radius += (wanted - _radius) * (1 - Math.Exp(-seconds * 2.5));
        _lastAlong = along - exit;
        // The mouths are heard from the ends, where they are drawn (HeardAt): first the one the ship went into (into the dark passage that
        // is the back of a mouth that stands there, not the passage's own entrance). Not the exit of the dark passage: nobody comes out of that one.
        if ((_boarding?.Mouth ?? _ride?.Entrance) is { } inward)
            _heardIn = (inward, Drawn(middle + _axis * entrance));
        if (_ride is { Dark: false } bound)
            _heardOut = (bound.Exit, Drawn(middle + _axis * exit));

        bool crossed = false;
        if (!_through)
        {
            if (along <= entrance && way_in != null)
            {
                // Outside still, behind the ship: the mouth it went into falls back towards the view.
                _tunnel.Hide();
                return new RideFrame(null, (_ride?.Entrance ?? _boarding!.Mouth, Drawn(middle + _axis * entrance), _radius / way_in.Radius), false, false);
            }
            _through = crossed = true;
            _crossedAt = t;
        }
        if (off > _radius * 0.95)
            _radius = off / Roomy; // never outside of it, whatever the view does
        Drone();
        if (_ride is { } r2 && t > flight.Seconds / 2 && along > exit && mouths(r2.Exit) is { } way_out)
        {
            // A view from ahead of the ship, out before it.
            _tunnel.Hide();
            return new RideFrame(null, (r2.Exit, Drawn(middle + _axis * exit), _radius / way_out.Radius), false, false);
        }
        Lit = Daylight(Math.Min(along - entrance, exit - along), _radius);
        TunnelShape shape = flight.At(t, _crossedAt, _radius);
        if (shape.Anchor == TunnelAnchor.Entrance)
            shape = shape with { Along = shape.Along - slip };
        bool shared = _ride?.Begins != null;
        int stretches = _ride == null ? 0 : shared ? TunnelRoute.Stretches(_ride.Seconds, _ride.Begins!.Value) : TunnelRoute.Stretches(_ride.Seconds + _pathOn);
        if (_ride is { Wide: true })
            stretches = Math.Min(1, stretches); // (the first stretch is always empty)
        if (shape.Anchor is TunnelAnchor.ShipEntranceBehind or TunnelAnchor.ShipExitAhead)
        {
            double gas = along - shape.Along;
            if (_changed)
                (_gasOn, _gasSince) = (!double.IsNaN(_gasSeen) && Math.Abs(gas - _gasSeen) < 12 * _radius ? gas - _gasSeen : 0, now);
            double k1 = Math.Clamp((now - _gasSince) / 4, 0, 1);
            shape = shape with { Along = shape.Along + _gasOn * (1 - k1 * k1 * (3 - 2 * k1)) };
            _gasSeen = along - shape.Along;
        }
        bool changed = _changed;
        _changed = false;
        bool flies = _ride is { Flies: true } && stretches > 0;
        // Everything is placed by the size the shader is told, a hair off the radius: so is where the end is in the gas, or the walls shifted
        // as the box goes from the end to the ship.
        double size = TunnelRoute.PackSize(_radius, shape.Anchor, stretches, _route, Indoors, flies);
        shape = shape with { Held = shape.Held * _radius / size };
        double flown = t + _pathOn;
        // The player's own place in there, in metres from the middle of their ship: between two ships, it is neither's.
        double mine = _own is { } own && TransitLanes.LaneAt(own) == lane ? Vector3D.Dot(own - middle, _axis) : 0;
        if (shared)
            flown += _easing.Along(now, seconds, flown * TunnelRoute.Speed + mine / size, changed) / TunnelRoute.Speed;
        // A ship that flies the tunnel itself goes over or under its bridges: told from where its gas begins, they are where the ship has them.
        // And so they are for everybody else in there, if all fly the one way.
        if (flies || shared)
            flown = Math.Max(0, flown + shape.Origin(size) / size / TunnelRoute.Speed);
        // (The Citizen walls run on by the picture's clock. Not for a ship that flies the tunnel itself, by the world's steps; nor once further along than can be told.)
        bool runs = _material.Citizen && !flies && stretches > 0 && flown < TunnelFlight.Longest;
        double? left = _runsOn.LeftOut(flown * TunnelRoute.Speed, runs ? PictureTime : double.NaN);
        if (_material.Citizen)
            shape = Glide.Of(shape, left ?? TunnelRoute.LeftOut(flown, stretches), Math.Min(along - entrance, exit - along) / size, size);
        Vector3D at = middle + _axis * shape.Along;
        if (flies)
        {
            // The ship flies the tunnel's bends itself (TunnelFlight), along the lane's line. The shader's bends start from
            // where its gas does, which may be a few radii off the ship: the box goes aside so their middle is where the ship is.
            double path = TunnelRoute.ToldPath(flown, stretches);
            var bends = new BentWay(new Way(middle, _axis), shape.Origin(size), size, path, TunnelFlight.ShaderBend(shape.Held) * TunnelFlight.Lasting(path));
            Bends = bends = bends with { Left = _easing.Aside(now, bends.At(mine), size, changed) };
            at += bends.Box;
        }
        DressForTheExit(mouths);
        Draw(at, shape.Anchor, shape.Held, null, stretches, flown);
        return new RideFrame(way_in != null ? _ride?.Entrance ?? _boarding?.Mouth : null, null, crossed, shut);
    }

    /// <summary>Set each frame: whether the player's ship is still coming out of its exit.</summary>
    public bool Emerging { get; set; }

    private const double Hair = 0.01; // metres the exit's end is kept ahead of a view still behind the real opening

    private double _outSince = double.NaN;
    private double _wokeExitAt = double.NaN;
    private double _noseLead; // how long before the view the ship's nose comes to the exit, in seconds
    private Pose? _ship;

    /// <summary>
    /// The middle of everything that travels, on the tunnel's axis. Along the tunnel the ship is where it is; across it, its sway
    /// is its own and must not take the tunnel with it.
    /// </summary>
    private Vector3D Middle(int lane)
    {
        Vector3D home = TransitLanes.PositionOf(lane);
        if (_ship is not { } ship || TransitLanes.LaneAt(ship.At) != lane)
            return home + _axis * (_ride?.Start ?? 0);
        Vector3D middle = ship.At + Vector3D.Transform((Vector3D)(_ride?.Middle ?? default), ship.Turn);
        return home + _axis * Vector3D.Dot(middle - home, _axis);
    }

    /// <summary>
    /// The ship is out in the world again, still behind its exit, and flies through it. A view behind the opening is in the
    /// tunnel, for as long as the ship is coming out and however often the view passes to and fro; one past it is outside.
    /// </summary>
    private bool Leaving(double now, Vector3D eye, Func<long, MouthView?> mouths, out RideFrame frame)
    {
        bool first = double.IsNaN(_leftLaneAt);
        if (first)
            _leftLaneAt = now;
        EndToast();
        MouthView? exit = _ride is { } ride ? mouths(ride.Exit) : null;
        frame = new RideFrame(null, null, false, first);
        double since = now - _leftLaneAt;
        if (exit == null || since > 30)
            return Out(now);
        double depth = Vector3D.Dot(eye - exit.Stands, exit.Axis);
        double off = (eye - exit.Stands - exit.Axis * depth).Length(), wide = Math.Max(_radius, exit.Radius);
        bool behind = Behind(depth, off, exit, wide);
        if (first && !behind && !(depth >= 0 && depth < Math.Max(0, _lastAlong) + 500 + 4 * exit.Radius && off < 3 * wide))
        {
            _tunnel.Hide();
            return false; // let out somewhere else (it left early, or died)
        }
        // The game shows a moved ship at rest for a moment before it plays its motion on. Until that has caught up, the exit comes
        // towards the view as it did.
        double ease = Math.Clamp(since / 0.8, 0, 1), late = _lastAlong + _ride!.SpeedOut * since - depth;
        double shift = Math.Abs(late) < 60 ? late * (1 - ease * ease * (3 - 2 * ease)) : 0;
        // In the tunnel until the view is past the real opening. Where the ship came out a little further back than its trip had it and
        // the view gets there within the ease, the end drawn nearer would go by first: let out there, the view had the exit's own back
        // in front of it for a frame, the red of the dark passage filling the screen. So that end waits a hair ahead of the view until
        // then (from past its end the tunnel would be drawn from the inside, filling the screen blue instead).
        if (behind)
        {
            shift = Math.Min(shift, -depth - Hair);
            _outSince = double.NaN;
            // The ship's nose sends a ripple over the surface, and the view is to see it running right up to the moment it goes through.
            // By this one clock alone: the server's word of the touch comes in the middle of it, and would start it over.
            double speed = Math.Max(1, _ride!.SpeedOut);
            if (first)
                _noseLead = Math.Max(0, -Doorway.Deep(exit.Radius) - depth) / speed;
            if (double.IsNaN(_wokeExitAt) && -(depth + shift) / speed <= Math.Max(Wake.Before, _noseLead))
                _wokeExitAt = now;
            _axis = exit.Axis;
            _radius = Math.Max(exit.Radius, off / Roomy);
            Lit = Daylight(depth + shift, _radius);
            Drone();
            // The server's ripple when it has reached us, otherwise one timed from the crossing, so the wave is seen from within whatever the netcode's timing.
            double? ripple = double.IsNaN(_wokeExitAt) ? null : Wake.Lasting(now - _wokeExitAt);
            // What lies beyond is really there from now on. The sky drawn in the opening until now lies over it and fades away over
            // ExitFade, so that stations, rocks and ships come out of it. But not over those who flew out ahead, and were in sight all along.
            Show(exit.Stands - exit.Axis * shift, exit.Axis, TunnelRoute.PackSize(_radius, TunnelAnchor.Exit, 0, _route, Indoors, flies: true, masked: Masked, outsideOnly: OutsideOnly),
                TunnelRoute.PackOut(ripple, TunnelRoute.Cleared(since, _exitFade), TunnelRoute.Spares(Spared, _radius)));
            frame = new RideFrame(_ride.Exit, null, false, false);
            // The view is still in there, and so is the player, unless their own place is out already: the first of the two out counts.
            Inside = _own is not { } own || TransitLanes.LaneAt(own) >= 0
                || Behind(Vector3D.Dot(own - exit.Stands, exit.Axis), Aside(own - exit.Stands, exit.Axis), exit, wide);
            return true;
        }
        frame = new RideFrame(null, null, _tunnel.Shown, false);
        return Out(now);
    }

    /// <summary>Outside. Done once the ship is too, and the view has stayed out for a moment.</summary>
    private bool Out(double now)
    {
        _tunnel.Hide();
        _drone?.FadeOut(1.2f);
        _drone = null;
        if (double.IsNaN(_outSince))
            _outSince = now;
        return now - _leftLaneAt < 30 && (Emerging || now - _outSince < 1) && _ride != null;
    }

    private void Draw(Vector3D at, TunnelAnchor anchor, double held, uint? ripple, int stretches, double t, bool tinted = false) =>
        Show(at, _axis, TunnelRoute.PackSize(_radius, anchor, stretches, _route, Indoors, flies: _ride is { Flies: true } && stretches > 0, masked: Masked, tinted: tinted, outsideOnly: OutsideOnly), ripple ?? TunnelRoute.Pack(t, held, stretches));

    private void Drone()
    {
        if (_drone != null || _lastTime < _droneAgainAt)
            return;
        _drone = _sounds.Play("tunnel", null, 0.7f * _volume, loop: true, fadeIn: 1.5f);
        _droneAgainAt = _lastTime + 5; // no sound to be had: not asked for again every frame
    }

    private double _droneAgainAt = double.NegativeInfinity;

    private void Tell(double now)
    {
        if (_ui == null || _ride is not { } ride || now - _toastAt < 0.25)
            return;
        _toastAt = now;
        double t = now - _inLaneSince, left = Math.Max(0, ride.Seconds - t);
        string line = $"{ride.Kilometres * Math.Clamp(t / ride.Seconds, 0, 1):N0} of {ride.Kilometres:N0} km at {ride.Kilometres / ride.Seconds:N0} km/s, {left:0} s to the exit.\nThe ship is held on course. To leave early, let go of the throttle, then hold it.";
        if (ride.Dark)
            line = $"You went in the wrong way, and there is no telling where it ends. {left:0} s.\n{(ride.Steers ? "Let go of the throttle, then hold it, to break out early." : "There is no steering here: hold on.")}";
        if (ride.Shut)
            line = $"The tunnel has been shut down. An exit opens for you in {left:0} s.";
        if (_toast == null || _toastShown == null) // (nothing is shown while a menu is open: tried again)
        {
            _toast = new NotificationViewModel("Wormhole", line, null);
            _toastShown = _ui.DisplayNotification(_toast);
        }
        else
            _toast.Content = line;
    }

    private void EndToast()
    {
        _toastShown?.Dispose();
        (_toastShown, _toast) = (null, null);
    }

    public void Dispose()
    {
        _drone?.FadeOut(1.2f);
        EndToast();
        _tunnel.Dispose();
        _farSky?.Dispose(); // (after the tunnel that was drawn with it)
    }
}
