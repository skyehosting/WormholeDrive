using Keen.VRage.Library.Mathematics;

namespace WormholeDrive.Rules;

/// <summary>
/// One other ship as the player sees it on the way through a wormhole. The server moves ships one by one: out of the world into a lane,
/// there to another place in the line than they had, and out again at the far end. So a ship ahead is gone the moment it is taken in, though the
/// player still sees where it was; and as the player is taken in, all behind are gone. Here its picture flies on from where it was seen
/// last, at the speed it had, and is brought to its ship once both are in the same place again, before that is near enough to be touched.
/// Told as metres ahead of the player's own ship and metres aside from the tunnel's middle: neither of the two changes as either
/// ship is moved, so nothing the player sees does.
/// </summary>
public sealed class FlownShip(Leg leg)
{
    private const double Least = 1.2;       // seconds: no picture is brought to its ship in less
    private const double Onward = 0.5;      // seconds: how far ahead one looks that goes by a ship still outside
    private const double Gentle = 60;       // m/s in a second, for whatever has time
    private const double Pace = 25;         // m/s: how fast one is brought to its ship outside, on the whole
    private const double Away = 100;        // m/s against the player: how fast one that isn't coming along is left behind, or runs off
    private const double Creep = 5;         // m/s: in a tunnel nothing ever stands, or flies backwards
    private const double Flow = 6;          // TunnelRoute.Speed: how many of its radii of wall go by in a second
    private const double Reach = 60;        // metres from hull to hull: so near a ship may be touched, and its picture stays with it as long as it can
    private const double Hurried = 80;      // m/s in a second: from so near it draws apart later, and harder
    private const double Overdue = 0.7;     // seconds: nobody is let out just now, whatever their turn
    private const double Soonest = 1.8;     // seconds before one of two so near is let out: then they draw apart in any case
    private const double Meets = 1.5;       // seconds after the time it was to be with its ship
    private const double Near = 0.5;        // metres: so far off it is given back to it then, at the most
    private const double Parted = 5;        // seconds
    private const double Swinging = 2.5;    // seconds: how long it takes to go into the tunnel's sway
    private const double Runs = 5;          // m/s against each other: two who have come up to their places keep them, until the server has one run on ahead

    private readonly Sideways _aside = new();
    private readonly Facing _facing = new();
    private Heading _along, _was, _sways; // (_sways: how much of the tunnel's sway its picture has, 0 to 1: a ship where it is has none)
    private double _swaysBy = double.NaN;
    private bool _placed, _parts;
    private double _landsAt = double.NaN;

    public Trail Trail { get; } = new(leg);
    /// <summary>It is drawn away from where it truly is, and since when.</summary>
    public bool Carried { get; private set; }
    public double CarriedSince { get; private set; }
    /// <summary>The player may see it: what they fly after is seen in the tunnel from the moment that is theirs. To somebody outside a ship that is taken in is gone in the mist, as ever.</summary>
    public bool Shown { get; set; }
    /// <summary>It is within sight in the lane, or was as the player was let out.</summary>
    public bool InSight { get; set; }
    /// <summary>Its place across the exit, as far as anybody knows it (<see cref="PlaceAcross"/>).</summary>
    public Vector3D? Place { get; set; }
    /// <summary>Nobody was in its lane as it was taken in.</summary>
    public bool Led { get; set; }

    /// <summary>Its middle as it is drawn, in metres ahead of the player's own ship's, and how fast that changes.</summary>
    public Heading Along => _along;
    /// <summary>Across and up from the tunnel's middle line.</summary>
    public Vector3D Aside => _aside.At;
    /// <summary>Where it is bound for, in metres ahead of the player's own ship, and in how many seconds: for the log.</summary>
    public (double At, double In) Bound { get; private set; }

    /// <summary>What the others keep clear of: its picture; or the ship itself, where it is by the time the player's own is (its place as it is drawn jerks with the server's word).</summary>
    public Next AsNext(in Moment m)
    {
        Heading now = Carried ? _along : new Heading(m.Line.Along(At(m)) - m.Self, SpeedOf(m) - m.Speed), was = Carried ? _was : now with { At = now.At - now.Speed * m.Dt };
        return new Next(was, now, Trail.Seen.Half, Trail.Seen.Wide, Aside, _aside.Speed, Order(m));
    }

    /// <summary>
    /// How far it truly has come on its way, only to tell who is ahead of whom: out before those in the lane, in the lane before those outside. NaN: it is somewhere else.
    /// </summary>
    private double Order(in Moment m) => m.LineOf(Trail) is { } line ? line.Along(Trail.Seen.At) + 1e6 * (int)Trail.Leg : double.NaN;

    /// <summary>Takes in this frame's news of it: whether its picture takes over now, and where the ship itself is drawn while it has none.</summary>
    /// <param name="outAt">When it is let out.</param>
    /// <param name="may">Its picture may take over at all (<see cref="FlyOn{T}.Gone"/>).</param>
    public void Begin(in Moment m, double outAt, bool may)
    {
        bool same = m.Together(Trail);
        if (Trail.Moved || m.Mine.Moved)
            (_landsAt, _parts) = (double.NaN, false);
        // (Where the game itself draws it: at the last place it has.)
        Heading itself = new(m.Line.Along(Trail.Seen.At) - m.Self, SpeedOf(m) - m.Speed);
        bool leaves = Trail.Moved || m.Mine.Moved || same && Trail.Leg == Leg.Lane && Parts(m, itself, outAt);
        if (may && !Carried && _placed && leaves && !Trail.Lost && (Trail.Leg != Leg.Before || Comes(m) || Stays(m)))
            // (With the player outside, or only just in, the tunnel doesn't sway yet: then it is in it from the start.)
            (Carried, CarriedSince, _sways, _swaysBy) = (true, m.Now, new Heading(m.Mine.Leg == Leg.Before || m.Mine.Moved ? 1 : 0, 0), m.Now + Swinging);
        _was = _along;
        if (Carried)
            return;
        _along = itself;
        _aside.Is(m.Me.Drawn.Aside(Trail.Seen.At), m.Line.Across(Trail.Seen.Speed) - m.Drift);
        _facing.Is(m.Me.Drawn, Trail.Seen.Turn);
        if (!_placed)
            _was = _along;
        _placed = same;
    }

    /// <summary>Moves its picture on by a frame.</summary>
    /// <param name="others">What it keeps clear of: all that has been moved already, the player's own ship last.</param>
    /// <param name="later">Those that haven't, where they were a frame ago: it makes room for them sideways.</param>
    public void Fly(in Moment m, double outAt, IReadOnlyList<Next> others, IReadOnlyList<Next> later)
    {
        Way? line = m.LineOf(Trail);
        double own = line?.Along(At(m)) ?? 0, speed = SpeedOf(m);
        Vector3D? place = null;
        bool lands = false, there = false, stays = m.Mine.Leg == Leg.Lane && Trail.Leg == Leg.Before && !Comes(m);
        switch (m.Mine.Leg, Trail.Leg)
        {
            case (Leg.Before, _):
                // It flies on through the tunnel behind the opening, whatever the player's ship does.
                Heading world = m.InWorld(_along);
                _along = m.FromWorld(world.Towards(double.IsNaN(Trail.SpeedIn) ? world.Speed : Trail.SpeedIn, Gentle, m.Dt));
                break;
            case (Leg.Lane, Leg.Before) when Comes(m):
            case (Leg.Lane, Leg.Lane) when m.Together(Trail):
                if (Parts(m, _along, outAt))
                {
                    DrawsApart(m, outAt);
                    place = Trail.Leg == Leg.Lane ? Place : null;
                }
                else if (Trail.Leg == Leg.Lane)
                    lands = InLane(m, own, speed, outAt, out there);
                else
                    // It flies in behind the player as if they had never been moved.
                    Go(m.Dt, Onward, own - m.On.At + (speed - m.On.Speed) * Onward, speed - m.On.Speed, Gentle);
                break;
            case (Leg.Lane, Leg.Before) when _along.At > 0 && Trail.Inside:
                // It has flown through the opening ahead of the player and wasn't taken in: it draws ahead into the mist.
                _along = _along.Towards(Away, Gentle, m.Dt);
                break;
            case (Leg.Lane, Leg.Before):
                // It stands before the opening, or in it, or flies by: it stays with the ring, and falls away into the mist with it.
                Go(m.Dt, Onward, m.Ring.At + own + (m.Ring.Speed + speed) * Onward, m.Ring.Speed + speed, Heading.Hardest);
                break;
            case (Leg.Lane, Leg.After):
                Leaves(m, own, speed);
                break;
            case (Leg.After, Leg.Lane):
            case (Leg.After, Leg.Before) when Comes(m):
                Follows(m, outAt);
                break;
            case (Leg.After, Leg.After):
                double off = own - m.Self - _along.At;
                if (double.IsNaN(_landsAt))
                    _landsAt = m.Now + Math.Max(Least, off > 0 ? Math.Sqrt(6 * off / Gentle) : Math.Max(-off / Math.Max(Pace, 0.5 * m.Speed), Math.Sqrt(6 * -off / Heading.Hardest))); // (never so fast that it would fly backwards)
                double wait = Math.Max(0, _landsAt - m.Now);
                there = Go(m.Dt, wait, own - m.Self + (speed - m.Speed) * wait, speed - m.Speed, Gentle);
                lands = true;
                break;
            default:
                // Into another lane, or out of the tunnel on the way: it isn't coming along. (Nor does it fly backwards behind the exit.)
                _along = _along.Towards(_along.At >= 0 ? Away : Math.Max(-Away, m.Mine.Leg == Leg.After ? Creep - m.Speed : -Away), Gentle, m.Dt);
                break;
        }
        // (Never backwards against the walls that go by: near the exit no faster than the player comes out.)
        double slowest = Creep - Math.Min(Flow * m.Me.Wide, m.Me.SpeedOut + Gentle * Math.Max(0, m.OutAt - m.Now));
        if (m.Mine.Leg == Leg.Lane && !stays && _along.Speed < slowest)
            _along = _was.Towards(slowest, Heading.Hardest, m.Dt);
        // (Long after both are out nobody but the player's own ship is worth keeping a picture away from where its ship is.)
        bool late = m.Mine.Leg == Leg.After && Trail.Leg == Leg.After && !(m.Now - Math.Max(m.Mine.OutAt, Trail.OutAt) < Parted);
        double order = Order(m);
        if (late)
            others = [others[^1]];
        foreach (Next other in others)
            KeepClear(other, order, m.Dt);
        // (The server may let them out the other way round than they went in. Then the picture gets to its ship round the player's own, not through it.)
        double truly = own - m.Self;
        bool round = late && truly * _along.At < 0 && Math.Abs(truly) > others[^1].Clear(Trail.Seen);
        bool aside = _aside.Step(m, _was.At, _along.At, Trail.Seen, line, At(m), place, lands && !double.IsNaN(_landsAt) ? Math.Max(_landsAt - m.Now, 0) : null, late, round, late ? others : [.. others.Take(others.Count - 1), .. later, others[^1]]);
        Swings(m, lands);
        _facing.Step(m.Dt, m.Me.Drawn, line, Trail.Seen.Turn, Trail.Moved || m.Mine.Moved);
        double apart = Math.Abs(m.Line.Along(Trail.Seen.At) - m.Self - _along.At);
        // (Over an uneven line the ship itself jerks to and fro by a metre, and the picture never quite meets it: after a while near by is good enough, and sooner the further off it is.)
        if (m.Now - _landsAt - Meets is > 0 and var waited)
            (there, aside, apart) = (true, true, Math.Max(apart, (m.Me.Drawn.Aside(Trail.Seen.At) - Aside).Length()) - Near * Math.Min(1, Math.Abs(_along.At) / 300 + waited / 10));
        if (lands && there && aside && _sways.At < 0.01 && _facing.Straight && m.Settled && apart < 0.05)
            Carried = false;
    }

    /// <summary>It is still outside with the player gone in: whether it is on its way in as well, behind the player's own ship.</summary>
    public bool Comes(in Moment m)
    {
        if (m.Mine.Leg == Leg.Before || Trail.Leg != Leg.Before)
            return false;
        Way entrance = m.Me.Entrance;
        return SpeedOf(m) > 3 && entrance.Along(At(m)) - Trail.Seen.Half < m.On.At - m.Me.Self.Half + 5 && entrance.Aside(At(m)).Length() < m.Me.Radius;
    }

    /// <summary>It is beside the player's own ship, and there is no room for it between that in the middle and the wall.</summary>
    public bool Squeezed(in Moment m) =>
        Math.Abs(_along.At) < Trail.Seen.Half + m.Me.Self.Half + Next.Room && Aside.Length() < 2 * m.Me.Wide && 0.95 * m.Me.Wide < m.Me.Self.Wide + 2 * Trail.Seen.Wide + Sideways.Berth;

    /// <summary>It comes out of the same exit, or has.</summary>
    public bool OnItsWay(in Moment m) => Trail.Leg == Leg.After || Trail.Leg == Leg.Lane && (!double.IsNaN(Trail.TakenAt) || Trail.Lane == (m.Mine.Leg == Leg.Lane ? m.Mine.Lane : m.Mine.From.Lane)) || Comes(m);

    /// <summary>It is still outside with the player gone in, and doesn't come after them; but they saw it a moment ago, before the opening or in it.</summary>
    private bool Stays(in Moment m)
    {
        if (m.Mine.Leg != Leg.Lane || Trail.Leg != Leg.Before)
            return false;
        double along = m.Me.Entrance.Along(At(m));
        return (along <= Trail.Seen.Half || Trail.Inside) && Math.Abs(along - m.On.At) - Trail.Seen.Half < Course.Mist(m.Me.Wide);
    }

    /// <summary>In how many seconds the server takes it in, if it goes on as it does: it pulls whoever is slower than 50 m/s (WormholeConfig.PullSpeed).</summary>
    public double TakenIn(in Moment m) => Math.Max(0, Trail.Seen.Half + Doorway.Deep(m.Me.Radius) - m.Me.Entrance.Along(At(m))) / Math.Max(50, SpeedOf(m));

    /// <summary>How fast it will be let out.</summary>
    public double SpeedOut(in Moment m) => double.IsNaN(Trail.SpeedIn) ? m.Me.SpeedOut : LetOut.Speed(Trail.SpeedIn, m.On.Speed, m.Me.SpeedOut);

    /// <summary>Where it is by the time the player's own ship was where this game has it.</summary>
    private Vector3D At(in Moment m) => Trail.Seen.On(m.Me.Self.Time);
    private double SpeedOf(in Moment m) => m.LineOf(Trail) is { } line ? Vector3D.Dot(Trail.Seen.Speed, line.Axis) : 0;

    private bool Go(double dt, double wait, double there, double speedThere, double push)
    {
        Bound = (there, wait);
        _along = _along.Step(dt, wait + dt, there, speedThere, push, out bool arrived);
        return arrived;
    }

    /// <summary>Where it is to be as the player comes out, for each is let out in its turn and flies on from there; and in how many seconds that is.</summary>
    private Heading AtLetOut(in Moment m, double outAt, out double left)
    {
        double fast = SpeedOut(m), half = Trail.Seen.Half, behind = outAt > m.OutAt ? Hidden(m, half) : m.OutFrom(half);
        left = Math.Max(0.1, m.OutAt - m.Now);
        return new Heading(m.OutFrom(m.Me.Self.Half) - behind + fast * (m.OutAt - outAt), fast - m.Me.SpeedOut);
    }

    /// <summary>
    /// One of the two is about to be let out, the player's own ship or this one; or the server has one of them run on ahead for that already, long before its
    /// turn maybe; or it is time to draw apart, if that is to be done gently. So it stays then.
    /// </summary>
    /// <param name="now">Where it is drawn now, and how fast it goes.</param>
    private bool Parts(in Moment m, in Heading now, double outAt)
    {
        Heading then = AtLetOut(m, outAt, out double left);
        // (Where this game didn't see one of them go in, it may still be coming up to its place.)
        bool runs = m.Now - Math.Max(Trail.TakenAt, m.Mine.TakenAt) > CatchUp.Longest(Seconds(m)) && Math.Abs(SpeedOf(m) - m.Speed) > Runs;
        bool near = !runs && Trail.Leg == Leg.Lane && Math.Abs(m.Line.Along(At(m)) - m.Self) - Trail.Seen.Half - m.Me.Self.Half < Reach;
        // (The far end is in use, or the server slow: as long as nobody is let out, whoever is near is seen where they are.)
        if (near && m.Late > Overdue)
            return _parts = false;
        double first = Math.Min(m.OutAt, outAt) - m.Now;
        if (near)
            return _parts |= first < Math.Min(Parting(m), Soonest) || Math.Abs(now.Push(left, then.At, then.Speed)) > Hurried;
        return _parts |= runs || first < Parting(m) || Math.Abs(now.Push(left, then.At, then.Speed)) > Gentle;
    }

    private static double Seconds(in Moment m) => double.IsNaN(m.Me.Seconds) ? 20 : m.Me.Seconds;
    private static double Parting(in Moment m) => LetOut.Parting(Seconds(m));

    /// <summary>
    /// The two are about to leave the lane. The server has the first of a line run on ahead then, far out of sight (Course.Running), or just takes it
    /// away. In the picture the two draw apart, and only as far as they will be when the player comes out.
    /// </summary>
    private void DrawsApart(in Moment m, double outAt)
    {
        Heading then = AtLetOut(m, outAt, out double left);
        Go(m.Dt, left, then.At, then.Speed, Heading.Hardest);
    }

    /// <summary>How far behind the exit a picture is as its ship is let out: behind the ring, that is, also where the ship itself is put before it.</summary>
    private static double Hidden(in Moment m, double half) => Math.Max(m.OutFrom(half), half + Next.Room);

    /// <summary>Both are in one lane. The picture goes straight to where the two will be against each other once both have come up to their places.</summary>
    /// <returns>Whether it may be brought to its ship.</returns>
    private bool InLane(in Moment m, double own, double speed, double outAt, out bool there)
    {
        there = false;
        double age = Trail.Age(m.Now), mine = m.Mine.Age(m.Now);
        if (Math.Min(age, mine) < CatchUp.Tells)
        {
            _along = new Heading(_along.At + _along.Speed * m.Dt, _along.Speed);
            return false;
        }
        double seconds = Seconds(m);
        CatchUp its = Of(speed, age, LetOut.Seconds(seconds, mine - age, m.Me.Gate), Trail.SpeedIn, m.Tunnel), my = Of(m.Speed, mine, seconds, m.On.Speed, m.Tunnel);
        if (double.IsNaN(_landsAt))
        {
            // (No time for that before the two part again, as in a short trip: then it goes straight on to where they come out.)
            _landsAt = m.Now + Math.Max(Least, Math.Max(its.Settled, my.Settled));
            _parts = m.Late <= Overdue && _landsAt > Math.Min(m.OutAt, outAt) - Parting(m);
        }
        double wait = Math.Max(0, _landsAt - m.Now), place = own - m.Self + its.Left(0) - my.Left(0);
        there = Go(m.Dt, wait, place - its.Left(wait) + my.Left(wait), its.Against(wait) - my.Against(wait), Gentle);
        return true;
    }

    private static CatchUp Of(double speed, double age, double seconds, double speedIn, double tunnel) =>
        CatchUp.Read(speed - tunnel, age, seconds, double.IsNaN(speedIn) ? 0 : speedIn - tunnel);

    /// <summary>It is out in the world again, and the player still in the lane: it flies out through the ring, and is where it should be as the player is let out too.</summary>
    private void Leaves(in Moment m, double own, double speed)
    {
        double left = Math.Max(0.1, m.OutAt - m.Now), to = m.OutFrom(m.Me.Self.Half) + own + speed * left;
        if (_along.Speed < -1 && to > _along.At)
            _along = _along.Towards(0, Gentle, m.Dt); // (one that is to be further off doesn't come nearer first)
        else
            Go(m.Dt, left, to, speed - m.Me.SpeedOut, Heading.Hardest);
    }

    /// <summary>The player is out, and it is still in the lane behind: its picture slows down in the tunnel behind the ring, to be where its ship will be let out, just then.</summary>
    private void Follows(in Moment m, double outAt)
    {
        double dt = m.Dt, wait = Math.Clamp(outAt - m.Now, 0, 30), there = -Hidden(m, Trail.Seen.Half);
        Heading was = m.InWorld(_along), bound = was.Step(dt, wait + dt, there, SpeedOut(m), Heading.Hardest, out _);
        Bound = (there - m.Self, wait);
        // (But it never stands, or flies backwards, for a tunnel doesn't let one; and it isn't seen at the ring before its turn.)
        double ring = Math.Max(there, -Trail.Seen.Half - 0.3 * Doorway.Deep(m.Me.ExitRadius)), room = Math.Max(0, there - was.At);
        double most = Math.Max(Math.Sqrt(2 * Gentle * room), room / Math.Max(wait, 0.01)), least = Math.Min(Creep, Math.Sqrt(2 * Gentle * Math.Max(0, ring - was.At)));
        double speed = Math.Max(Math.Min(bound.Speed, most), least);
        _along = m.FromWorld(speed == bound.Speed ? bound : was.Towards(speed, Heading.Hardest, dt));
    }

    /// <summary>
    /// Never into another that is ahead of it or behind it: whichever side of that it was on, it stays there. Unless that is the wrong side: one that is taken up where it
    /// is may be ahead of the picture of a ship that truly flies ahead of it, and neither would ever get to its own ship.
    /// </summary>
    private void KeepClear(in Next other, double order, double dt)
    {
        if (!other.InLine(Aside, _was.At, Trail.Seen) || _was.At * other.Was.At < 0)
            return; // (the player's own ship is between the two, and both keep clear of that)
        int side = _was.At >= other.Was.At ? 1 : -1;
        if (side * (order - other.Order) < -other.Clear(Trail.Seen))
            return;
        double clear = side * other.Clear(Trail.Seen);
        _along = _along.Keep(_was, other.Was with { At = other.Was.At + clear }, other.Now with { At = other.Now.At + clear }, side, dt);
    }

    /// <summary>How much of the tunnel's sway it goes with: all of it as a picture in the tunnel, none as it is brought to its ship, which the tunnel sways round.</summary>
    private void Swings(in Moment m, bool lands)
    {
        double by = lands && !double.IsNaN(_landsAt) ? _landsAt : _swaysBy;
        if (lands)
            _swaysBy = m.Now + Swinging;
        _sways = _sways.Step(m.Dt, Math.Max(by - m.Now, 0) + m.Dt, lands ? 0 : 1, 0, 5, out _);
    }

    /// <summary>It can be drawn: all of it could be worked out.</summary>
    public bool Sound => double.IsFinite(_along.At + _along.Speed + (_aside.At + _aside.Speed).Length());

    /// <summary>Its picture is out of sight: it is where it is again, wherever that is.</summary>
    public void LetGo() => (Carried, _placed, Shown) = (false, false, false);

    /// <summary>Everything is measured from another ship from now on, that much further back.</summary>
    public void MeasureFrom(double further) => _along = _along with { At = _along.At + further };

    /// <summary>It has none of the tunnel's sway yet, and gets into it from now on.</summary>
    public void SwaysFrom(double now) => (_sways, _swaysBy) = (default, now + Swinging);

    /// <summary>The tunnel's middle was moved across, by the other way round.</summary>
    public void MeasureFrom(Vector3D across) => _aside.Shift(across);

    /// <summary>Where it is drawn: for all of it, and for those of its parts that are still where it was.</summary>
    public Picture Drawn(in Moment m)
    {
        Way drawn = m.Me.Drawn;
        Vector3D to = drawn.Place(drawn.Along(m.Me.Self.At) + _along.At, Aside);
        Quaternion turn = _facing.In(drawn);
        if (m.Mine.Leg == Leg.Lane && !m.Me.Sway.IsNone)
        {
            // In the tunnel as it is drawn, which sways round the player's ship. (Beside that the picture keeps still, for it is the ship it could touch.)
            double near = Math.Clamp((Math.Abs(_along.At) - Trail.Seen.Half - m.Me.Self.Half) / 100, 0, 1);
            Tilt sway = Tilt.Between(Tilt.None, m.Me.Sway, Math.Clamp(_sways.At, 0, 1) * near * near * (3 - 2 * near));
            (to, turn) = (sway.Still(m.Me.Pivot, to), sway.Still(turn));
        }
        return new Picture(From(Trail.Seen.At, Trail.Seen.Turn), Trail.Before(m.Now) is { } was ? From(was.At, was.Turn) : null);

        Carry From(Vector3D at, Quaternion ship) => new(at, to, Quaternion.Normalize(turn * Quaternion.Inverse(ship)));
    }
}
