using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// All the other ships about a player on their way through a wormhole, and where each is drawn (<see cref="FlownShip"/>). Only what the
/// player's own game shows: no ship is moved, and nobody else sees any of it. Told of the player's own ship and of all others about it once a
/// frame, it works out by itself who is taken in, who is let out and when, and hands back a picture for those that are to be drawn away from
/// where they are.
/// </summary>
/// <typeparam name="T">What the caller knows a ship by.</typeparam>
public sealed class FlyOn<T> where T : notnull
{
    private const double Longest = 30;      // seconds after the player is out: whoever isn't out by then isn't waited for any longer (two of the longest ships, one after the other, take 16)
    private const double Forever = 300;    // seconds: a picture that has lasted so long is a mistake
    private const double Off = 0.5;        // metres
    private const double Leaps = 5;        // m/s from one frame to the next, and what the tunnel gains or loses as it drifts to its middle: at most twice the opening's radius a second, each second (Settling)
    private const double Untold = 1.5;      // seconds in a lane without a word of the trip: then there is no tunnel about the player either

    private const double Hangs = 1;         // seconds: no frame counts as longer than this
    private const double AsMoved = 0.5;    // seconds: a server that keeps no far ships in a game takes them out of it as they are moved

    private readonly Dictionary<T, FlownShip> _ships = [];
    private Cruise _cruise = new();
    private Trail _mine = new(Leg.Before);
    private T? _own;
    private readonly List<InTurn> _out = []; // those who may still be in the exit
    private double _last = double.NaN, _onTime, _open = double.PositiveInfinity; // (_open: when the first of all was let out)
    private Heading _on;
    private bool _led, _aboard, _leave, _keeps;
    private bool _still = true;
    private Vector3D _drawn, _aside, _across;
    private Vector3D? _drift;
    private double _ring = double.NaN;
    private Moment _moment;

    /// <summary>What is worth a line in the log: the ship, and what became of its picture.</summary>
    public event Action<T, string>? Tells;

    public Leg Mine => _mine.Leg;
    public bool Any => _ships.Values.Any(s => s.Carried);
    /// <summary>
    /// Somebody who came along is still behind the exit, or on the way out of it: until they are through the player goes on seeing all of what is in there,
    /// as they do while it is their own (WormholeClient, _ownExit).
    /// </summary>
    public bool HoldsExit => _mine.Leg == Leg.After && _ships.Values.Any(s => s.CarriedSince > 0 && s.OnItsWay(_moment) && _moment.Self + s.Along.At < s.Trail.Seen.Half && _moment.Self + s.Along.At > -1000);
    /// <summary>
    /// How far ahead of the middle of the player's own ship those reach who fly out of the exit before it and are in sight all along: the sky that is laid over the exit's
    /// hole for a moment as the player is let out (WormholePixel.hlsl, FarCover) begins behind them. 0: nobody. As it is by the next frame, for the tunnel is drawn first.
    /// </summary>
    public double Spared => _ships.Values.Where(s => s.InSight).Select(s => s.Along.At + s.Trail.Seen.Half + 0.1 * Math.Max(0, s.Along.Speed)).Append(0).Max();
    /// <summary>
    /// Another ship is beside the player's own, on their way in or in the tunnel, and couldn't stay there with the player's in the middle: too little room to the wall. The tunnel
    /// waits for it (<see cref="Settling"/>).
    /// </summary>
    public bool Squeezes => _mine.Leg is Leg.Before or Leg.Lane && _own != null && _ships.Values.Any(s => (s.Carried || _moment.Together(s.Trail)) && s.Squeezed(_moment));
    public FlownShip? Ship(T ship) => _ships.GetValueOrDefault(ship);

    /// <summary>How a ship is drawn; null: where it is.</summary>
    public Picture? Of(T ship) => _ships.TryGetValue(ship, out FlownShip? flown) && flown is { Carried: true, Shown: true } ? flown.Drawn(_moment) : null;

    /// <summary>Everybody is drawn where they are again: the trip is over, the player has died or left, or the setting went off.</summary>
    public void Forget()
    {
        _ships.Clear();
        _out.Clear();
        (_mine, _own, _cruise, _last, _led, _leave) = (new Trail(Leg.Before), default, new Cruise(), double.NaN, false, false);
        (_ring, _open) = (double.NaN, double.PositiveInfinity);
    }

    /// <summary>
    /// A ship has left this player's game altogether. If that was as it, or the player, was moved, and no ship was ever kept in this game that far off, then this server keeps no ships in a game that are so far
    /// off as a lane is (EnforceSceneSubset: not as the game comes, but another plugin may switch it on). There is nothing to draw then until the two are in one place
    /// again, and whoever was held in sight until then would only be gone the more suddenly: so for the rest of this way all are left to be drawn where they are.
    /// </summary>
    public void Gone(T ship)
    {
        if (_ships.Remove(ship, out FlownShip? s) && s.Trail.Known && _mine.Known
            && !_keeps && (s.Trail.Moved || _moment.Now - Math.Max(s.Trail.MovedAt, _mine.MovedAt) < AsMoved || s.Trail.Leg == Leg.Before && _mine.Leg == Leg.Before && s.TakenIn(_moment) < AsMoved)
            && (s.Trail.Leg == Leg.Before ? _mine.Leg != Leg.Before || _moment.Me.Entrance.Along(s.Trail.Seen.At) > 0 : OnWay(s.Trail) && !_moment.Together(s.Trail)) && !_leave)
        {
            _leave = true;
            Tells?.Invoke(ship, "it has left this player's game on its way through, so on this way all are drawn where they are");
        }
    }

    /// <param name="now">The game's clock, in seconds.</param>
    /// <param name="own">The player's own ship.</param>
    /// <param name="others">Everyone else near the opening, in a lane, or near the exit; never the player's own ship, nor what is joined to it.</param>
    public void Step(double now, T own, Onlooker me, IReadOnlyCollection<(T Ship, Sighted Seen)> others)
    {
        double dt = double.IsNaN(_last) ? 0 : Math.Clamp(now - _last, 0, Hangs);
        _last = now;
        // (One that stands is not told of again: where it is, it is now as well.)
        double newest = others.Select(o => o.Seen.Time).Append(me.Self.Time).Where(t => !double.IsNaN(t)).DefaultIfEmpty(now).Max();
        Sighted Timed(Sighted seen) => double.IsNaN(seen.Time) || seen.Stands ? seen with { Time = newest } : seen;
        me = me with { Self = Timed(me.Self) };
        if (_own is { } before && !before.Equals(own))
            ChangeShip(before, own, me, others);
        _own = own;
        Sighted was = _mine.Seen;
        bool known = _mine.Known;
        double speedWas = known ? Vector3D.Dot(was.Speed, _moment.Line.Axis) : 0;
        _mine.See(now, me.Self, me.Entrance, me.Aboard ? null : me.Radius, me.Exit);
        if (_mine.Leg == Leg.Elsewhere || _mine.Lost || _mine.Leg == Leg.Lane && double.IsNaN(me.Seconds) && _mine.Age(now) > Untold)
        {
            // It left early, was thrown out, or went another way: nobody is where they were. Or the server says nothing of the trip.
            Forget();
            return;
        }
        foreach ((T ship, Sighted seen) in others)
            See(now, ship, Timed(seen), me);
        Keeps(now);
        // (The exit of a ship's wormhole stood open before the player went in: then, as with a gate, every trip from there on is as long as the way.)
        me = me with { Gate = me.Gate || _mine.TakenAt > _open };
        if (_mine.Moved && _mine.Leg == Leg.Lane)
        {
            (_on, _onTime) = (new Heading(me.Entrance.Along(was.At), Vector3D.Dot(was.Speed, me.Entrance.Axis)), was.Time);
            _led = !_ships.Values.Any(s => s.Trail.Leg == Leg.Lane && s.Trail.Lane == _mine.Lane);
        }
        else if (_mine.Moved && _mine.Leg == Leg.After)
            IsOut(now, InLine(now, me.SpeedOut, _mine.TakenAt, _mine, me), me);
        if (me.Tunnel is { } told)
            _cruise.Told(told);
        else if (_led && _mine.Leg == Leg.Lane)
            _cruise.Read(Vector3D.Dot(me.Self.Speed, me.Entrance.Axis), _mine.Age(now), double.IsNaN(me.Seconds) ? 20 : me.Seconds, _on.Speed);

        Way line = _mine.Leg == Leg.Before ? me.Entrance : _mine.Leg == Leg.Lane ? new Way(TransitLanes.PositionOf(_mine.Lane), me.Entrance.Axis) : me.Exit ?? me.Drawn;
        double self = line.Along(me.Self.At), speed = Vector3D.Dot(me.Self.Speed, line.Axis);
        Vector3D drawn = line.Aside(me.Drawn.Middle), drift = known && !_mine.Moved && dt > 0 ? (drawn - _drawn) / dt : Vector3D.Zero;
        Vector3D aside = me.Drawn.Aside(me.Self.At), by = aside - _aside - _across * dt;
        (_aside, _across) = (aside, me.Drawn.Across(me.Self.Speed));
        if (_mine.Moved && known && by.LengthSquared() > Off * Off)
            // (The trip isn't told yet, or was over before the tunnel had settled, and their ship is in the middle at once: the others stay where they are against that.)
            foreach (FlownShip s in _ships.Values)
                s.MeasureFrom(by);
        if (_still && !me.Sway.IsNone && (me.Sway.Shift.LengthSquared() > 0.1 || Math.Abs(me.Sway.Turn.W) < 0.99999))
            foreach (FlownShip s in _ships.Values)
                s.SwaysFrom(now); // (told only now as well: the tunnel swings over at once, and they go after it softly)
        _still = me.Sway.IsNone;
        if (_mine.Leg != Leg.Lane || _mine.Moved)
            _drift = Vector3D.Zero; // (from where it is drawn first it sets out softly)
        else if (_drift is { } went && (drift - went).Length() > Leaps + 2 * Math.Max(me.Radius, me.ExitRadius) * dt)
        {
            // (Only now the server's word came of where in the opening they went in, and the tunnel was put right round their ship at once: the others stay where they are against that.)
            foreach (FlownShip s in _ships.Values)
                s.MeasureFrom(_drawn - drawn);
            (drift, _drift) = (Vector3D.Zero, null);
        }
        else
            _drift = drift;
        _drawn = drawn;
        // (In the frame in which it is moved it flies on at the speed it has from then on: what goes with it goes on with it.)
        _moment = new Moment(now, dt, me, _mine, line, self, speed, known && !_mine.Moved ? speedWas : speed, _on with { At = _on.At + _on.Speed * (me.Self.Time - _onTime) }, _cruise.Speed, 0, drift);
        double ring = double.IsNaN(me.EntranceDrawn) ? -_moment.On.At : me.EntranceDrawn;
        _moment = _moment with { Ring = new Heading(ring, _mine.Moved || double.IsNaN(_ring) || dt <= 0 ? -_moment.On.Speed : (ring - _ring) / dt) };
        _ring = _mine.Leg == Leg.Lane ? ring : double.NaN;
        Move(now, me);
        foreach ((T ship, FlownShip s) in _ships.Where(s => s.Value.Carried && (!s.Value.Sound || Over(s.Value, now, me))).ToList())
        {
            Tells?.Invoke(ship, s.Sound ? $"out of sight {s.Along.At:+0;-0} m off after {now - s.CarriedSince:0.0} s, let go" : "couldn't be worked out, let go");
            s.LetGo();
        }
        foreach (T gone in _ships.Where(s => now - s.Value.Trail.SeenAt > 0.5).Select(s => s.Key).ToList())
            _ships.Remove(gone);
    }

    /// <summary>How deep behind the exit a ship's bow is as it is let out; null where they are put before it.</summary>
    private static double? Deep(Onlooker me) => me.Ahead >= 0 ? Doorway.Deep(me.ExitRadius) : null;

    private void See(double now, T ship, in Sighted seen, Onlooker me)
    {
        if (!_ships.TryGetValue(ship, out FlownShip? flown))
            _ships[ship] = flown = new FlownShip(_mine.Leg == Leg.After ? Leg.After : Leg.Before);
        Trail its = flown.Trail;
        Leg was = its.Leg;
        its.See(now, seen, me.Entrance, me.Radius, me.Exit);
        if (its.Moved && its.Leg == Leg.Lane && !its.Lost)
            flown.Led = !_ships.Values.Any(s => s != flown && s.Trail.Leg == Leg.Lane && s.Trail.Lane == its.Lane) && !(_mine.Leg == Leg.Lane && _mine.Lane == its.Lane);
        if (was != Leg.After && its.Leg == Leg.After && OnWay(its))
        {
            IsOut(now, InLine(its.OutAt, its.SpeedOut, its.TakenAt, its, me), me);
            _open = Math.Min(_open, its.OutAt);
        }
        if (flown.Led && its.Leg == Leg.Lane)
            _cruise.Read(Vector3D.Dot(seen.Speed, me.Entrance.Axis), its.Age(now), 20, its.SpeedIn);
    }

    /// <summary>One in the line at the exit. Its place there goes by where it was seen to go in, or is about to; where that isn't known, all wait for it.</summary>
    private static InTurn InLine(double ready, double speed, double taken, Trail its, Onlooker me)
    {
        Sighted seen = its.Seen;
        if (me.Place == null || double.IsNaN(taken))
            return new InTurn(ready, seen.Half, speed);
        return new InTurn(ready, seen.Half, speed, PlaceAcross.AtExit(its.Leg == Leg.Before ? me.Entrance.Aside(seen.At) : its.WentInAt, me.Radius, me.ExitRadius, 2 * seen.Wide), seen.Wide) { TakenIn = taken };
    }

    private void IsOut(double now, in InTurn ship, Onlooker me)
    {
        _out.RemoveAll(s => s.Ready + LetOut.Clears(s.Half, Deep(me), s.Speed) < now);
        _out.Add(ship);
    }

    /// <summary>Whether a ship is, or was, in a lane of this way: seen going in here, or in the player's own lane. (Other wormholes' ships are about as well, in lanes of theirs.)</summary>
    private bool OnWay(Trail its)
    {
        int lane = its.Leg == Leg.Lane ? its.Lane : its.From.Lane, mine = _mine.Leg == Leg.Lane ? _mine.Lane : _mine.From.Lane;
        return !double.IsNaN(its.TakenAt) || lane >= 0 && lane == mine;
    }

    /// <summary>Works out whose turn it is when, and moves every picture on: those nearest to the player first, for the next ones keep clear of them.</summary>
    private void Move(double now, Onlooker me)
    {
        Dictionary<FlownShip, double> turns = Turns(now, me);
        foreach (FlownShip s in _ships.Values)
        {
            bool carried = s.Carried;
            s.Begin(_moment, turns.GetValueOrDefault(s, now + 60), !_leave);
            // (As soon as they don't go through after all, they are somebody who looks on, and nothing would hide it from them out there.)
            s.Shown = me.EyesIn || _mine.Leg != Leg.Before || me.Aboard && (s.Shown || _aboard && s.Trail.Moved);
            if (s.Carried && !carried)
                Tells?.Invoke(_ships.First(o => o.Value == s).Key, $"its picture flies on from {s.Along.At:+0;-0} m ({_mine.Leg}, {s.Trail.Leg})");
        }
        // Those that are where they are, then the pictures; and the player's own ship, which all keep clear of before anything else.
        _aboard = me.Aboard;
        List<Next> others = _ships.Values.Where(s => !s.Carried && _moment.Together(s.Trail)).Select(s => s.AsNext(_moment)).ToList();
        others.Add(new Next(default, default, me.Self.Half, me.Self.Wide, me.Drawn.Aside(me.Self.At), _moment.Line.Across(me.Self.Speed) - _moment.Drift));
        var pictures = _ships.Where(s => s.Value.Carried).OrderBy(s => Math.Abs(s.Value.Along.At)).ToList();
        List<Next> later = pictures.Select(s => s.Value.AsNext(_moment)).ToList(); // (sideways two of them make room for one another, so whoever is moved first has to know of the next)
        foreach ((T ship, FlownShip s) in pictures)
        {
            later.RemoveAt(0);
            s.Fly(_moment, turns.GetValueOrDefault(s, now + 60), others, later);
            others.Insert(others.Count - 1, s.AsNext(_moment));
            if (!s.Carried)
                Tells?.Invoke(ship, $"it is where it is drawn, {s.Along.At:+0;-0} m off, after {now - s.CarriedSince:0.0} s");
        }
        if (_mine.Leg != Leg.After)
            foreach (FlownShip s in _ships.Values)
                s.InSight = _mine.Leg == Leg.Lane && (s.Carried ? s.Shown : _moment.Together(s.Trail)) && s.Along.At - s.Trail.Seen.Half < Course.Mist(me.Wide) + me.Self.Half;
    }

    /// <summary>Once a ship was in this game for a while with the player ten thousand kilometres away, the server keeps far ships in it, and one that is gone is no more.</summary>
    private void Keeps(double now)
    {
        if (!_keeps)
            _keeps = _ships.Values.Any(s => s.Trail.SeenAt == now && s.Trail.Leg != _mine.Leg && (s.Trail.Leg == Leg.Lane || _mine.Leg == Leg.Lane) && now - Math.Max(s.Trail.MovedAt, _mine.MovedAt) > 2 * AsMoved);
    }

    /// <summary>When everybody in the lane is let out, the player's own ship among them, and those who are still on their way in behind it.</summary>
    private Dictionary<FlownShip, double> Turns(double now, Onlooker me)
    {
        List<FlownShip> line = _ships.Values.Where(s => s.Trail.Leg == Leg.Lane && (_mine.Leg == Leg.Lane ? s.Trail.Lane == _mine.Lane : OnWay(s.Trail)) || s.Comes(_moment))
            .OrderByDescending(s => s.Trail.Leg).ThenByDescending(s => _moment.LineOf(s.Trail)!.Value.Along(s.Trail.Seen.At)).ToList();
        int ahead = _mine.Leg == Leg.Lane ? line.Count(s => s.Trail.Leg == Leg.Lane && _moment.Line.Along(s.Trail.Seen.At) > _moment.Self) : 0;
        double mine = double.IsNaN(me.Left) ? now + 60 : now + me.Left;
        var all = new List<InTurn>();
        InTurn own = InLine(mine, me.SpeedOut, _mine.TakenAt, _mine, me);
        for (int i = line.Count - 1; i >= 0; i--)
        {
            FlownShip s = line[i];
            double taken = s.Trail.Leg == Leg.Lane ? s.Trail.TakenAt : now + s.TakenIn(_moment), half = s.Trail.Seen.Half, speed = s.SpeedOut(_moment);
            if (i == ahead - 1)
                all.Insert(0, own);
            // (One this game hasn't seen go in: those ahead of the player come out just before them, those behind as soon as it is their turn.)
            double ready = !double.IsNaN(taken) && !double.IsNaN(me.Seconds) ? taken + LetOut.Seconds(me.Seconds, taken - _mine.TakenAt, me.Gate) : i < ahead ? all[0].Ready - LetOut.Clears(half, Deep(me), speed) : now;
            all.Insert(0, InLine(ready, speed, taken, s.Trail, me));
            s.Place = double.IsFinite(all[0].Wide) ? all[0].Aside : null;
        }
        if (_mine.Leg == Leg.Lane && ahead == line.Count)
            all.Add(own);
        else if (_mine.Leg == Leg.Lane && ahead == 0)
            all.Insert(0, own);
        double[] turns = LetOut.Turns(now, Deep(me), _out, all);
        // (Nobody was let out though it was their turn, and the way was free.)
        double late = all.Count > 0 && (_mine.Leg == Leg.Lane || line[0].Trail.Leg == Leg.Lane) ? Math.Max(0, now - Math.Max(all[0].Ready, LetOut.Free(all[0], Deep(me), _out))) : 0;
        _moment = _moment with { OutAt = _mine.Leg == Leg.Lane ? turns[ahead] : _mine.OutAt, Late = late };
        return line.Select((s, i) => (s, At: turns[_mine.Leg == Leg.Lane && i >= ahead ? i + 1 : i])).ToDictionary(s => s.s, s => s.At);
    }

    /// <summary>The player has crossed over to another ship: everything is measured from that one now, and is drawn where it was.</summary>
    private void ChangeShip(T before, T own, Onlooker me, IReadOnlyCollection<(T Ship, Sighted Seen)> others)
    {
        Sighted? left = others.Where(o => o.Ship.Equals(before)).Select(o => (Sighted?)o.Seen).FirstOrDefault();
        _ships.Remove(own);
        if (left is not { } old || old.Lane != me.Self.Lane)
        {
            Forget();
            return;
        }
        double by = me.Drawn.Along(old.At) - me.Drawn.Along(me.Self.At);
        foreach (FlownShip s in _ships.Values)
            s.MeasureFrom(by);
        _mine.Take(me.Self);
    }

    /// <summary>Whether a ship's picture is over: out of sight, and its ship not in the same place as the player's.</summary>
    private bool Over(FlownShip s, double now, Onlooker me)
    {
        double off = Math.Abs(s.Along.At) - s.Trail.Seen.Half - me.Self.Half;
        if (_mine.Leg == Leg.After && s.Trail.Leg != Leg.After)
            return off > 2000 || now - _mine.OutAt > Longest;
        return !_moment.Together(s.Trail) && (off > Course.Mist(me.Wide) + 20 || now - s.CarriedSince > Forever);
    }
}
