using Keen.VRage.Library.Mathematics;
using WormholeDrive.Rules;

namespace WormholeDrive.Tests;

/// <summary>The worst of something, and when that was.</summary>
struct Worst(double value)
{
    public double Value = value;
    public string Where = "";
    public void More(double v, Func<string> where) { if (v > Value) (Value, Where) = (v, where()); }
    public void Less(double v, Func<string> where) { if (v < Value) (Value, Where) = (v, where()); }
    public override readonly string ToString() => $"{Value:0.00} ({Where})";
}

/// <summary>
/// Watches one ship as one player sees it, frame by frame, and keeps the worst of all that may not happen. What the game itself draws
/// (a ship where it is) is not ours to judge: a ship it has heard of a step later than of the player's own stands metres off for a frame. So jumps count
/// only for pictures, from the frame in which one takes over from its ship (which flew as the server says) to the one in which it hands back;
/// and along the tunnel always against the player's own ship, for that is what the player's eyes go with. (Across it against the tunnel, or that ship,
/// whichever is smoother: as a pilot turns away behind the exit, all that is in there jerks alike by the same late word; and as one who flies slanted is taken
/// in, the server has their ship fly straight from one step to the next, so that the walls and all that is in there stop going sideways at once, as today.)
/// </summary>
sealed class Judge(Client client, Traveller other)
{
    private Look _was;
    private Vector3D _speed, _against;
    private Leg _leg;
    private double _at = double.NaN, _dt = double.NaN, _lostAt = double.NaN;
    private bool _hasSpeed;
    /// <summary>Less of a ship than this in the mist and nobody sees what it does.</summary>
    public const double Faint = 0.02;
    private double _began = double.NaN; // (its speed against the tunnel in the frame in which its picture took over from it)
    /// <summary>Nearer than this to the eye the tunnel's mist hides nothing: what goes or comes at once further off is the mist's doing.</summary>
    private double Clear => 0.6 * Course.Mist(client.Wide);

    public Client Client => client;
    public Traveller Other => other;

    /// <summary>Metres further than its speed a frame ago explains.</summary>
    public Worst Jump = new(0);
    /// <summary>m/s from one frame to the next, and the same by the time between them.</summary>
    public Worst Change = new(0), Push = new(0);
    /// <summary>Between its hull and the player's own ship's, in metres, while its picture flies: below 0 they are in one another.</summary>
    public Worst Gap = new(double.PositiveInfinity);
    /// <summary>Seconds it was gone from sight, having gone out from one frame to the next.</summary>
    public Worst Gone = new(0);
    public int Blinks, PopUps;
    /// <summary>Times it came up out of the mist at once where the game itself draws it: as the player's own opening clears for them (Boarding), as today.</summary>
    public int Clears;
    /// <summary>
    /// Times it went out of sight or came into it from one frame to the next, nearer than the mist hides anything, whatever the reason. More than what
    /// <see cref="Broken"/> forbids: also as the opening becomes the player's own or their eyes pass it, and where something solid stands behind it.
    /// </summary>
    public int AtOnce;
    /// <summary>Seconds in which a ship that has gone in, and is there as the view opens up, was too deep in there to be seen from before the opening.</summary>
    public double TooDeep;
    /// <summary>And as the player comes out and looks back: seconds until one that was in sight in the tunnel is so again through the exit's hole.</summary>
    public Worst BackIn = new(0);
    private double _seenAt = double.NaN, _rimAt = double.NaN;
    public string FirstBlink = "", FirstPopUp = "";
    /// <summary>m/s against the tunnel, or against the opening it is behind: below 0 it flies backwards.</summary>
    public Worst Slowest = new(double.PositiveInfinity);
    /// <summary>Metres it reaches out of the wall.</summary>
    public Worst Wall = new(double.NegativeInfinity);
    /// <summary>Metres from where it is while its hull is within 25 m of the player's ship and goes with it, or within 5 m.</summary>
    public Worst Reach = new(0), Touch = new(0);
    /// <summary>For how many seconds it was drawn more than 5 m off with its hull so near; and how many of them were not in the last seconds before one of the two is let out.</summary>
    public double ReachFor, ReachEarly;
    /// <summary>The least that its hull truly had to the player's own while both were in one place: what is less than nothing there isn't ours either.</summary>
    public double TrueGap = double.PositiveInfinity;
    /// <summary>Metres from where it is in the frame in which the player is let out after it.</summary>
    public double AtLetOut = double.NaN;
    /// <summary>Seconds on end in which it is in plain sight in the tunnel and doesn't move on in it.</summary>
    public Worst Stands = new(0);
    private double _movedAt = double.NaN;
    /// <summary>Degrees by which its picture turned in one frame.</summary>
    public Worst Turns = new(0);
    /// <summary>Metres from where it is, long after both are out, if it is nearer than a kilometre.</summary>
    public Worst Stays = new(0);
    private double Long => client.World.Ships.Any(s => s.HeldFor > 0) ? 20 : 12; // seconds (out the other way round, one has to get past the other first)
    public double CarriedFor;
    /// <summary>Seconds for which a ship was drawn elsewhere that isn't on this way at all.</summary>
    public double Meddled;
    public Worst FastestIn = new(0);

    public void See(double now)
    {
        if (other.Stranger != null && client.Seen != null && client.Of(other).Carried)
            Meddled += double.IsNaN(_at) ? 0 : now - _at;
        if (other.Where == Stretch.Away || client.Me.Where == Stretch.Away)
        {
            _at = now;
            return; // (thrown out of the tunnel: then it is gone, and rightly so)
        }
        if (client.Seen == null || client.Me.StopsAt != null)
            return; // (nothing has come from the server yet; or this one doesn't go through, and nothing is to be any different for them)
        Look look = client.Of(other);
        double dt = now - _at;
        string Here() => $"{now:0.00} s, {look.At.Z:+0.0;-0.0} m, {look.How}";
        if (!double.IsNaN(_at) && dt > 0)
        {
            if (look.Carried)
                CarriedFor += dt;
            bool ours = (look.Carried || _was.Carried) && Math.Max(look.Share, _was.Share) > Faint;
            if (look.There && _was.There)
            {
                if (ours)
                    Turns.More(Degrees(_was.Turn, look.Turn), Here);
                bool same = client.Leg == _leg; // (as the player's own ship is moved, the opening is another one)
                Vector3D speed = (look.At - _was.At) / dt, line = (look.Line - _was.Line) / dt, against = same ? line : new Vector3D(line.X, line.Y, look.Against.Z);
                if (!_was.Carried)
                    (_speed, _against, _hasSpeed) = (_was.Told, _was.Against, true);
                if (_hasSpeed && ours)
                {
                    double across = Math.Min(Side(speed - _speed), Side(against - _against));
                    double change = Math.Sqrt(across * across + (speed.Z - _speed.Z) * (speed.Z - _speed.Z));
                    Jump.More(change * dt, Here);
                    Change.More(change, Here);
                    if (look.Carried)
                    {
                        // (As it hands back it may be 5 cm off, which is no push. And what the eye sees of one is an angle: from 60 m on it is told as it would look at 60 m.)
                        double push = change / (_was.Carried ? 0.5 * (dt + _dt) : dt);
                        Push.More(push / Math.Max(1, look.At.Length() / 60), Here);
                    }
                }
                bool rides = client.Leg == Leg.Lane && other.Where == Stretch.Entrance && other.StopsAt != null; // (it stands at the entrance, and that falls away behind faster than the walls flow by)
                if (look.Carried && !rides)
                {
                    // (In the lane the walls flow by at 6 of their radii a second: TunnelRoute.Speed. Behind an opening they stand still against it.)
                    double own = client.Leg == Leg.Lane ? Math.Max(client.Me.SpeedIn, 6 * client.Wide) : look.Against.Z - look.Told.Z;
                    if (!_was.Carried)
                        _began = speed.Z + own;
                    // (What it did itself as its picture began is not the picture's doing: that may only get better.)
                    if (_was.Carried && look.Inside && _was.Share > 0.05 && !(speed.Z + own >= _began - 1 && _began < 0))
                        Slowest.Less(speed.Z + own, Here);
                    if (double.IsNaN(_movedAt) || speed.Z + own > 3 || !look.Inside || look.Share < 0.3)
                        _movedAt = now;
                    Stands.More(now - _movedAt, Here);
                    if (look.Share > 0.05)
                        FastestIn.More(Math.Abs(speed.Z), Here);
                }
                else
                    _movedAt = now;
                (_speed, _against, _hasSpeed) = (speed, against, true);
            }
            else
                _hasSpeed = false;
            if (look.There && look.Carried && look.Share > Faint)
            {
                double side = new Vector3D(look.At.X, look.At.Y, 0).Length(), ends = Math.Abs(look.At.Z) - other.Hull.HalfLength - client.Me.Hull.HalfLength, sides = side - (other.Hull.Width + client.Me.Hull.Width) / 2;
                Gap.Less(Math.Max(ends, sides), Here);
                if (look.Inside)
                    Wall.More(new Vector3D(look.Line.X, look.Line.Y, 0).Length() + other.Hull.Width / 2 - client.Wide, Here);
            }
            if (look.There && look.Together && client.Newest.TryGetValue(other, out Sighted seen))
            {
                Vector3D apart = seen.At - client.Seen!.Self.At;
                Way line = client.Seen.Drawn;
                double ends = Math.Abs(Vector3D.Dot(apart, line.Axis)) - other.Hull.HalfLength - client.Me.Hull.HalfLength, sides = line.Across(apart).Length() - (other.Hull.Width + client.Me.Hull.Width) / 2, gap = Math.Max(ends, sides);
                TrueGap = Math.Min(TrueGap, gap);
                if (gap < 25 && Vector3D.Dot(seen.Speed - client.Seen.Self.Speed, line.Axis) is > -5 and < 5) // (and they fly side by side: else nobody gets from one to the other)
                {
                    Reach.More(look.Off, Here);
                    if (look.Off > 5)
                    {
                        ReachFor += dt;
                        if (Math.Min(Left(client.Me, now), Left(other, now)) > 4.5)
                            ReachEarly += dt;
                    }
                }
                if (gap < 5) Touch.More(look.Off, Here);
                if (client.Leg == Leg.After && double.IsNaN(AtLetOut) && !double.IsNaN(other.OutAt) && !double.IsNaN(client.Me.TakenAt) && Vector3D.Dot(apart, line.Axis) > 0)
                    AtLetOut = look.Off;
            }
            if (look.Carried && look.Together && client.Leg == Leg.After && now - Math.Max(other.OutAt, client.Me.OutAt) > Long && Math.Abs(look.At.Z) < 1000)
                Stays.More(look.Off, Here);
            // (The first look at a ship is no coming into sight: there was no frame before it.)
            if (_was != default && (_was.Share >= 0.5 && look.Share < 0.25 && Math.Abs(_was.Near) < Clear || _was.Share < 0.05 && look.Share >= 0.5 && Math.Abs(look.Near) < Clear))
                AtOnce++;
            if (_was.Share >= 0.5 && look.Share < 0.25 && !look.Rim && !(_was.How.StartsWith("past the drawn") && look.How == "in the lane") && Math.Abs(_was.Near) < Clear) // (the end of the tunnel goes by it: then it is in the mist)
            {
                (Blinks, _lostAt) = (Blinks + 1, now);
                if (FirstBlink == "")
                    FirstBlink = $"{now:0.00} s, {_was.Near:+0;-0} m from the eye, {_was.How} -> {look.How}, {_was.Share:0.00} -> {look.Share:0.00}";
            }
            if (client.Opens && _was.Share < 0.05 && look.Share >= 0.5)
                TooDeep = now - _seenAt;
            else if (_was.Share < 0.05 && look.Share >= 0.5 && !_was.Rim && Math.Abs(look.Near) < Clear)
            {
                if (!ours)
                    Clears++;
                else
                    PopUps++;
                if (ours && FirstPopUp == "")
                    FirstPopUp = $"{now:0.00} s, {look.Near:+0;-0} m from the eye, {_was.How} -> {look.How}, {_was.Share:0.00} -> {look.Share:0.00}";
            }
            if (_was.Share >= 0.5 && look.Share < 0.25 && look.Rim && client.Leg == Leg.After)
                _rimAt = now;
            if (!double.IsNaN(_rimAt) && look.Share >= 0.5)
            {
                BackIn.More(now - _rimAt, Here);
                _rimAt = double.NaN;
            }
            if (!double.IsNaN(_lostAt))
            {
                Gone.More(now - _lostAt, Here);
                if (look.Share >= 0.5)
                    _lostAt = double.NaN;
            }
        }
        if (look.Share >= 0.5)
            _seenAt = now;
        (_was, _at, _dt, _leg) = (look, now, dt, client.Leg);
    }

    private static double Left(Traveller s, double now) => s.TakenAt + s.Seconds - now;

    /// <summary>What may not happen, each with its limit: what is broken, in words.</summary>
    public IEnumerable<string> Broken()
    {
        // (A frame that hangs for a twentieth of a second more: there 150 m/s in a second is up to a metre.)
        if (Jump.Value > 1.1) yield return $"jumps by {Jump}";
        if (Push.Value > 200) yield return $"is pushed by {Push} m/s in a second";
        if (Gap.Value < Math.Min(0, TrueGap) - 0.01) yield return $"is in the player's own ship: {Gap}";
        if (Blinks > 0 && !client.Streams) yield return $"blinks out: {FirstBlink}, for {Gone} s";
        if (PopUps > 0 && !client.Streams) yield return $"comes out of nothing: {FirstPopUp}";
        if (Meddled > 0) yield return $"is drawn elsewhere for {Meddled:0.0} s, though it isn't on this way";
        if (Wall.Value > 0) yield return $"reaches out of the wall: {Wall}";
        if (Turns.Value > 3) yield return $"turns in one frame by {Turns} degrees";
        if (Stays.Value > 1) yield return $"is off long after both are out: {Stays}";
        if (!client.World.Kind.HasFlag(Server.InFront))
            foreach (string b in Later())
                yield return b;
    }

    /// <summary>
    /// What isn't held against the pictures, but told: an old server (0.7.22 to 0.8.12) with rock behind the gate lets the next one out a second later, in
    /// front of the ring and maybe onto the one before. No picture can make that good.
    /// </summary>
    public IEnumerable<string> Excused() => client.World.Kind.HasFlag(Server.InFront) ? Later() : [];

    private IEnumerable<string> Later()
    {
        if (Slowest.Value < (client.World.Kind.HasFlag(Server.RealGap) ? 3 : 4)) yield return $"flies backwards or stands: {Slowest} m/s";
        if (Stands.Value > 0.3) yield return $"stands for {Stands} s";
        if (Touch.Value > 0.06) yield return $"is off where it could be touched: {Touch}";
        if (!client.World.Ships.Any(s => s.HeldFor > 0) && AtLetOut > (other.Pilot != null ? 65 : 30)) yield return $"is {AtLetOut:0.0} m off as the player comes out";
    }

    private static double Degrees(Quaternion a, Quaternion b) => 2 * Math.Acos(Math.Min(1, Math.Abs((double)Quaternion.Dot(a, b)))) * 180 / Math.PI;
    private static double Side(Vector3D v) => new Vector3D(v.X, v.Y, 0).Length();
}

/// <summary>Two others against each other, as one player sees them.</summary>
sealed class Between(Client client, Traveller one, Traveller two)
{
    public Worst Gap = new(double.PositiveInfinity);
    /// <summary>The least they truly have between them, where both are in one place.</summary>
    public double TrueGap { get; private set; } = double.PositiveInfinity;
    /// <summary>
    /// They are in one another in the picture, and never were in truth. (Not held against it where the server lets them out the other way round: one has to get past the other then.)
    /// </summary>
    public bool Broken => !client.World.Ships.Any(s => s.HeldFor > 0) && Gap.Value < Math.Min(0, TrueGap) - 0.01;
    public bool Of(Client c) => c == client;
    public string Who => $"{one.Name} and {two.Name} for {client.Me.Name}";

    public void See(double now)
    {
        Look a = client.Of(one), b = client.Of(two);
        if (client.Newest.TryGetValue(one, out Sighted first) && client.Newest.TryGetValue(two, out Sighted second) && client.Seen is { } me && (first.At - second.At).LengthSquared() < 1e8)
        {
            Vector3D truly = first.At - second.At;
            TrueGap = Math.Min(TrueGap, Math.Max(Math.Abs(Vector3D.Dot(truly, me.Drawn.Axis)) - one.Hull.HalfLength - two.Hull.HalfLength, me.Drawn.Across(truly).Length() - (one.Hull.Width + two.Hull.Width) / 2));
        }
        if (!a.There || !b.There || !(a.Carried || b.Carried) || Math.Min(a.Share, b.Share) < Judge.Faint)
            return;
        Vector3D apart = a.At - b.At;
        double ends = Math.Abs(apart.Z) - one.Hull.HalfLength - two.Hull.HalfLength, sides = new Vector3D(apart.X, apart.Y, 0).Length() - (one.Hull.Width + two.Hull.Width) / 2;
        Gap.Less(Math.Max(ends, sides), () => $"{now:0.00} s, {a.At.Z:+0.0;-0.0} m and {b.At.Z:+0.0;-0.0} m");
    }
}
